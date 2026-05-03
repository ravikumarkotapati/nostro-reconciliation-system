using Reconciliation.Core.Interfaces;
using System.Threading;

namespace Reconciliation.Infrastructure.Observability;

public sealed class InMemoryAppMetrics : IAppMetrics
{
    private long _retryCount;
    private long _deadlockCount;
    private long _failedTransactionCount;
    private long _processedCount;
    private long _duplicateCount;
    private long _lastProcessingLatencyMs;

    public void IncrementRetry() =>
        Interlocked.Increment(ref _retryCount);

    public void IncrementDeadlock() =>
        Interlocked.Increment(ref _deadlockCount);

    public void IncrementFailedTransaction() =>
        Interlocked.Increment(ref _failedTransactionCount);

    public void IncrementProcessed() =>
        Interlocked.Increment(ref _processedCount);

    public void IncrementDuplicate() =>
        Interlocked.Increment(ref _duplicateCount);

    public void RecordProcessingLatency(long elapsedMilliseconds) =>
        Interlocked.Exchange(ref _lastProcessingLatencyMs, elapsedMilliseconds);

    public AppMetricSnapshot Snapshot()
    {
        return new AppMetricSnapshot(
            Interlocked.Read(ref _retryCount),
            Interlocked.Read(ref _deadlockCount),
            Interlocked.Read(ref _failedTransactionCount),
            Interlocked.Read(ref _processedCount),
            Interlocked.Read(ref _duplicateCount),
            Interlocked.Read(ref _lastProcessingLatencyMs));
    }
}