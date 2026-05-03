using Reconciliation.Core.Interfaces;

namespace Reconciliation.Worker;

public sealed class MetricsReporter : BackgroundService
{
    private readonly ILogger<MetricsReporter> _logger;
    private readonly IAppMetrics _metrics;

    public MetricsReporter(
        ILogger<MetricsReporter> logger,
        IAppMetrics metrics)
    {
        _logger = logger;
        _metrics = metrics;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var snapshot = _metrics.Snapshot();

            _logger.LogInformation(
                "METRICS RetryCount={RetryCount}, DeadlockCount={DeadlockCount}, FailedTransactionCount={FailedTransactionCount}, ProcessedCount={ProcessedCount}, DuplicateCount={DuplicateCount}, LastLatencyMs={LastLatencyMs}",
                snapshot.RetryCount,
                snapshot.DeadlockCount,
                snapshot.FailedTransactionCount,
                snapshot.ProcessedCount,
                snapshot.DuplicateCount,
                snapshot.LastProcessingLatencyMs);

            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        }
    }
}