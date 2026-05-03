using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Polly;
using Reconciliation.Core.Interfaces;
using Reconciliation.Core.Models;
using System.Diagnostics;

namespace Reconciliation.Infrastructure.Services;

public sealed class ReconciliationService : IReconciliationService
{
    private readonly IReconciliationRepository _repository;
    private readonly ILogger<ReconciliationService> _logger;
    private readonly IAppMetrics _metrics;
    private readonly IAsyncPolicy _resiliencePolicy;

    public ReconciliationService(
        IReconciliationRepository repository,
        ILogger<ReconciliationService> logger,
        IAppMetrics metrics)
    {
        _repository = repository;
        _logger = logger;
        _metrics = metrics;

        var retryPolicy = Policy
            .Handle<SqlException>(ex => ex.Number == 1205)
            .WaitAndRetryAsync(
                retryCount: 5,
                sleepDurationProvider: attempt =>
                    TimeSpan.FromMilliseconds(250 * Math.Pow(2, attempt)),
                onRetry: (exception, delay, attempt, context) =>
                {
                    _metrics.IncrementRetry();
                    _metrics.IncrementDeadlock();

                    _logger.LogWarning(
                        exception,
                        "SQL deadlock detected. RetryAttempt={Attempt}, DelayMs={DelayMs}",
                        attempt,
                        delay.TotalMilliseconds);
                });

        var circuitBreakerPolicy = Policy
            .Handle<SqlException>()
            .CircuitBreakerAsync(
                exceptionsAllowedBeforeBreaking: 3,
                durationOfBreak: TimeSpan.FromSeconds(30),
                onBreak: (exception, duration) =>
                {
                    _logger.LogError(
                        exception,
                        "Circuit breaker OPEN. DB calls paused for {Seconds} seconds",
                        duration.TotalSeconds);
                },
                onReset: () =>
                {
                    _logger.LogInformation("Circuit breaker CLOSED. DB calls resumed");
                },
                onHalfOpen: () =>
                {
                    _logger.LogWarning("Circuit breaker HALF-OPEN. Testing DB availability");
                });

        _resiliencePolicy = Policy.WrapAsync(
            circuitBreakerPolicy,
            retryPolicy);
    }

    public async Task<ProcessingResult> ProcessAsync(
        ReconciliationMessage message,
        CancellationToken cancellationToken)
    {
        using var logScope = _logger.BeginScope(new Dictionary<string, object>
        {
            ["MessageId"] = message.MessageId,
            ["CorrelationId"] = message.CorrelationId
        });

        var stopwatch = Stopwatch.StartNew();

        try
        {
            _logger.LogInformation("Processing reconciliation message");

            ProcessingResult result = await _resiliencePolicy.ExecuteAsync(
                async ct =>
                {
                    return await _repository.SaveProcessedMessageAsync(
                        message,
                        ct);
                },
                cancellationToken);

            stopwatch.Stop();

            _metrics.RecordProcessingLatency(stopwatch.ElapsedMilliseconds);

            if (result.Duplicate)
                _metrics.IncrementDuplicate();
            else
                _metrics.IncrementProcessed();

            _logger.LogInformation(
                "Message processing completed. Status={Status}, LatencyMs={LatencyMs}",
                result.Status,
                stopwatch.ElapsedMilliseconds);

            return result;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();

            _metrics.IncrementFailedTransaction();

            _logger.LogError(
                ex,
                "Transaction failed. MessageId={MessageId}",
                message.MessageId);

            try
            {
                await _repository.MarkFailedAsync(
                    message,
                    ex.Message,
                    cancellationToken);
            }
            catch (Exception failureLogEx)
            {
                _logger.LogError(
                    failureLogEx,
                    "Failed to record failed transaction. MessageId={MessageId}",
                    message.MessageId);
            }

            return ProcessingResult.Failed(ex.Message);
        }
    }
}