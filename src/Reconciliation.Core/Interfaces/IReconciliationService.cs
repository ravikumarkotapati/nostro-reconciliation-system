using Reconciliation.Core.Models;

namespace Reconciliation.Core.Interfaces;

public interface IReconciliationService
{
    Task<ProcessingResult> ProcessAsync(
        ReconciliationMessage message,
        CancellationToken cancellationToken);
}