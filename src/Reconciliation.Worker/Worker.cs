using Reconciliation.Messaging;

namespace Reconciliation.Worker;

public sealed class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private readonly MqConsumer _consumer;

    public Worker(
        ILogger<Worker> logger,
        MqConsumer consumer)
    {
        _logger = logger;
        _consumer = consumer;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Reconciliation Worker started");

        await _consumer.StartAsync(stoppingToken);
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Graceful shutdown requested");
        return base.StopAsync(cancellationToken);
    }
}