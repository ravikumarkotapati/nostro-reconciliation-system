namespace Reconciliation.Core.Interfaces;

public interface IAppMetrics
{
    void IncrementRetry();
    void IncrementDeadlock();
    void IncrementFailedTransaction();
    void IncrementProcessed();
    void IncrementDuplicate();
    void RecordProcessingLatency(long elapsedMilliseconds);

    AppMetricSnapshot Snapshot();
}

public sealed record AppMetricSnapshot(
    long RetryCount,
    long DeadlockCount,
    long FailedTransactionCount,
    long ProcessedCount,
    long DuplicateCount,
    long LastProcessingLatencyMs);