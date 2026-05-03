using Reconciliation.Core.Models;

namespace Reconciliation.Core.Interfaces;

public interface IReconciliationRepository
{
    Task<ProcessingResult> SaveProcessedMessageAsync(
        ReconciliationMessage message,
        CancellationToken cancellationToken);

    Task MarkFailedAsync(
        ReconciliationMessage message,
        string errorMessage,
        CancellationToken cancellationToken);
}