using Microsoft.Extensions.Logging.Abstractions;
using Reconciliation.Core.Interfaces;
using Reconciliation.Core.Models;
using Reconciliation.Infrastructure.Observability;
using Reconciliation.Infrastructure.Services;

namespace Reconciliation.Tests;

public class FailureHandlingTests
{
    [Fact]
    public async Task ProcessAsync_WhenRepositoryFails_ReturnsFailedAndMarksFailure()
    {
        var repository = new FailingRepository();
        var metrics = new InMemoryAppMetrics();

        var service = new ReconciliationService(
            repository,
            NullLogger<ReconciliationService>.Instance,
            metrics);

        var message = new ReconciliationMessage
        {
            MessageId = "MSG-FAIL-001",
            CorrelationId = "CORR-FAIL-001",
            Payload = "{\"amount\":100}"
        };

        var result = await service.ProcessAsync(message, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal("FAILED", result.Status);
        Assert.Equal(1, repository.FailureMarkedCount);
    }

    private class FailingRepository : IReconciliationRepository
    {
        public int FailureMarkedCount { get; private set; }

        public Task<ProcessingResult> SaveProcessedMessageAsync(
            ReconciliationMessage message,
            CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("Simulated database failure");
        }

        public Task MarkFailedAsync(
            ReconciliationMessage message,
            string errorMessage,
            CancellationToken cancellationToken)
        {
            FailureMarkedCount++;
            return Task.CompletedTask;
        }
    }
}