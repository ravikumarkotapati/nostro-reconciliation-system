namespace Reconciliation.Core.Models;

public sealed class ReconciliationMessage
{
    public string MessageId { get; set; } = string.Empty;
    public string CorrelationId { get; set; } = string.Empty;
    public string Payload { get; set; } = string.Empty;
    public DateTime ReceivedAtUtc { get; set; } = DateTime.UtcNow;
    public int BackoutCount { get; set; }
}