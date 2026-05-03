using IBM.WMQ;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Reconciliation.Core.Interfaces;
using Reconciliation.Core.Models;
using System.Collections;
using Microsoft.Extensions.Configuration;
using System.Text;

namespace Reconciliation.Messaging;

public sealed class MqConsumer
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<MqConsumer> _logger;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly SemaphoreSlim _concurrency;

    public MqConsumer(
        IConfiguration configuration,
        ILogger<MqConsumer> logger,
        IServiceScopeFactory scopeFactory)
    {
        _configuration = configuration;
        _logger = logger;
        _scopeFactory = scopeFactory;

        var maxConcurrency =
            _configuration.GetValue<int?>("Worker:MaxConcurrency") ?? 1;

        _concurrency = new SemaphoreSlim(maxConcurrency, maxConcurrency);
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("MQ Consumer starting...");

        var properties = new Hashtable
        {
            { MQC.TRANSPORT_PROPERTY, MQC.TRANSPORT_MQSERIES_MANAGED },
            { MQC.HOST_NAME_PROPERTY, _configuration["MQ:Host"] },
            { MQC.PORT_PROPERTY, _configuration.GetValue<int>("MQ:Port") },
            { MQC.CHANNEL_PROPERTY, _configuration["MQ:Channel"] },
            { MQC.USER_ID_PROPERTY, _configuration["MQ:User"] },
            { MQC.PASSWORD_PROPERTY, _configuration["MQ:Password"] }
        };

        try
        {
            using var queueManager =
                new MQQueueManager(_configuration["MQ:QueueManager"], properties);

            _logger.LogInformation(
                "Connected to IBM MQ. QueueManager={QueueManager}",
                _configuration["MQ:QueueManager"]);

            using var inputQueue = queueManager.AccessQueue(
                _configuration["MQ:QueueName"],
                MQC.MQOO_INPUT_AS_Q_DEF |
                MQC.MQOO_FAIL_IF_QUIESCING |
                MQC.MQOO_INQUIRE);

            using var backoutQueue = queueManager.AccessQueue(
                _configuration["MQ:BackoutQueueName"],
                MQC.MQOO_OUTPUT |
                MQC.MQOO_FAIL_IF_QUIESCING);

            using var deadLetterQueue = queueManager.AccessQueue(
                _configuration["MQ:DeadLetterQueueName"],
                MQC.MQOO_OUTPUT |
                MQC.MQOO_FAIL_IF_QUIESCING);

            _logger.LogInformation(
                "Queues opened. Input={InputQueue}, Backout={BackoutQueue}, DLQ={DLQ}",
                _configuration["MQ:QueueName"],
                _configuration["MQ:BackoutQueueName"],
                _configuration["MQ:DeadLetterQueueName"]);

            while (!cancellationToken.IsCancellationRequested)
            {
                await _concurrency.WaitAsync(cancellationToken);

                try
                {
                    var mqMessage = new MQMessage();

                    var getOptions = new MQGetMessageOptions
                    {
                        Options =
                            MQC.MQGMO_WAIT |
                            MQC.MQGMO_SYNCPOINT |
                            MQC.MQGMO_FAIL_IF_QUIESCING,

                        WaitInterval =
                            _configuration.GetValue<int?>("MQ:WaitIntervalMs") ?? 3000
                    };

                    inputQueue.Get(mqMessage, getOptions);

                    var payload = ReadPayload(mqMessage);

                    var messageId = Convert.ToBase64String(mqMessage.MessageId);

                    var correlationId =
                        mqMessage.CorrelationId is { Length: > 0 }
                            ? Convert.ToBase64String(mqMessage.CorrelationId)
                            : Guid.NewGuid().ToString("N");

                    var reconciliationMessage = new ReconciliationMessage
                    {
                        MessageId = messageId,
                        CorrelationId = correlationId,
                        Payload = payload,
                        BackoutCount = mqMessage.BackoutCount,
                        ReceivedAtUtc = DateTime.UtcNow
                    };

                    using var logScope = _logger.BeginScope(new Dictionary<string, object>
                    {
                        ["MessageId"] = messageId,
                        ["CorrelationId"] = correlationId
                    });

                    _logger.LogInformation(
                        "MQ message received. BackoutCount={BackoutCount}, Payload={Payload}",
                        mqMessage.BackoutCount,
                        payload);

                    var maxBackoutCount =
                        _configuration.GetValue<int?>("MQ:MaxBackoutCount") ?? 3;

                    if (mqMessage.BackoutCount >= maxBackoutCount)
                    {
                        PutToQueue(
                            backoutQueue,
                            payload,
                            correlationId,
                            "Backout threshold reached");

                        queueManager.Commit();

                        _logger.LogWarning(
                            "Poison message moved to backout queue. MessageId={MessageId}",
                            messageId);

                        continue;
                    }

                    using var scope = _scopeFactory.CreateScope();

                    var service =
                        scope.ServiceProvider.GetRequiredService<IReconciliationService>();

                    var result =
                        await service.ProcessAsync(reconciliationMessage, cancellationToken);

                    if (result.Success)
                    {
                        queueManager.Commit();

                        _logger.LogInformation(
                            "MQ message committed. Status={Status}",
                            result.Status);
                    }
                    else
                    {
                        PutToQueue(
                            deadLetterQueue,
                            payload,
                            correlationId,
                            result.ErrorMessage ?? "Processing failed");

                        queueManager.Commit();

                        _logger.LogError(
                            "Message moved to DLQ. Error={Error}",
                            result.ErrorMessage);
                    }
                }
                catch (MQException ex)
                    when (ex.ReasonCode == MQC.MQRC_NO_MSG_AVAILABLE)
                {
                    _logger.LogInformation(
                        "No MQ messages available. QueueDepth={QueueDepth}",
                        inputQueue.CurrentDepth);
                }
                catch (MQException ex)
                    when (ex.ReasonCode == MQC.MQRC_NOT_AUTHORIZED)
                {
                    _logger.LogError(
                        ex,
                        "MQRC 2035 authorization failure. Check channel, CHLAUTH, user/password and queue permissions.");

                    throw;
                }
                catch (MQException ex)
                {
                    _logger.LogError(
                        ex,
                        "IBM MQ failure. ReasonCode={ReasonCode}, CompletionCode={CompletionCode}",
                        ex.ReasonCode,
                        ex.CompletionCode);

                    TryBackout(queueManager);
                }
                catch (OperationCanceledException)
                    when (cancellationToken.IsCancellationRequested)
                {
                    _logger.LogInformation("MQ consumer cancellation requested");
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Unexpected processing failure. MQ unit of work will be backed out.");

                    TryBackout(queueManager);
                }
                finally
                {
                    _concurrency.Release();
                }
            }
        }
        catch (MQException ex)
            when (ex.ReasonCode == MQC.MQRC_NOT_AUTHORIZED)
        {
            _logger.LogCritical(
                ex,
                "Unable to start MQ consumer due to MQRC 2035 authorization failure.");

            throw;
        }
    }

    private static string ReadPayload(MQMessage message)
    {
        message.Seek(0);
        return message.ReadString(message.MessageLength);
    }

    private static void PutToQueue(
        MQQueue queue,
        string originalPayload,
        string correlationId,
        string reason)
    {
        var message = new MQMessage
        {
            Format = MQC.MQFMT_STRING,
            CharacterSet = 1208
        };

        var correlationBytes =
            Encoding.UTF8.GetBytes(correlationId.PadRight(24)[..24]);

        message.CorrelationId = correlationBytes;

        var escapedReason = reason.Replace("\"", "\\\"");
        var escapedPayload = originalPayload.Replace("\"", "\\\"");

        message.WriteString(
            "{ " +
            $"\"reason\": \"{escapedReason}\", " +
            $"\"originalPayload\": \"{escapedPayload}\"" +
            " }");

        var putOptions = new MQPutMessageOptions
        {
            Options =
                MQC.MQPMO_SYNCPOINT |
                MQC.MQPMO_FAIL_IF_QUIESCING
        };

        queue.Put(message, putOptions);
    }

    private static void TryBackout(MQQueueManager queueManager)
    {
        try
        {
            queueManager.Backout();
        }
        catch
        {
            // Best-effort rollback only.
        }
    }
}