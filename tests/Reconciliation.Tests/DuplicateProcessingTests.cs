using Microsoft.Extensions.Logging.Abstractions;
using Reconciliation.Core.Interfaces;
using Reconciliation.Core.Models;
using Reconciliation.Infrastructure.Observability;
using Reconciliation.Infrastructure.Services;

namespace Reconciliation.Tests;

public class DuplicateProcessingTests
{
    [Fact]
    public async Task ProcessAsync_WhenDuplicateMessage_ReturnsDuplicate()
    {
        var repository = new DuplicateRepository();
        var metrics = new InMemoryAppMetrics();

        var service = new ReconciliationService(
            repository,
            NullLogger<ReconciliationService>.Instance,
            metrics);

        var message = new ReconciliationMessage
        {
            MessageId = "MSG-DUP-001",
            CorrelationId = "CORR-DUP-001",
            Payload = "{\"amount\":100}"
        };

        var result = await service.ProcessAsync(message, CancellationToken.None);

        Assert.True(result.Success);
        Assert.True(result.Duplicate);
        Assert.Equal("DUPLICATE", result.Status);
    }

    private class DuplicateRepository : IReconciliationRepository
    {
        public Task<ProcessingResult> SaveProcessedMessageAsync(
            ReconciliationMessage message,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(ProcessingResult.DuplicateMessage());
        }

        public Task MarkFailedAsync(
            ReconciliationMessage message,
            string errorMessage,
            CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }
}