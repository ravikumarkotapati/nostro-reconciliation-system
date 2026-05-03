using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Reconciliation.Core.Models;
using Reconciliation.Persistence.Repositories;

namespace Reconciliation.Tests;

public class SqlIntegrationTests
{
    private readonly IConfiguration _configuration;

    public SqlIntegrationTests()
    {
        _configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                {
                    "ConnectionStrings:SqlServer",
                    "Server=localhost,1433;Database=ReconDB;User Id=sa;Password=Your_password123;TrustServerCertificate=True;"
                }
            })
            .Build();
    }

    [Fact]
    public async Task SaveProcessedMessageAsync_WhenNewMessage_InsertsSuccessfully()
    {
        var repository = new ReconciliationRepository(
            _configuration,
            NullLogger<ReconciliationRepository>.Instance);

        var message = new ReconciliationMessage
        {
            MessageId = "INT-MSG-" + Guid.NewGuid(),
            CorrelationId = "INT-CORR-001",
            Payload = "{\"amount\":200}",
            ReceivedAtUtc = DateTime.UtcNow
        };

        var result = await repository.SaveProcessedMessageAsync(
            message,
            CancellationToken.None);

        Assert.True(result.Success);
        Assert.False(result.Duplicate);
        Assert.Equal("PROCESSED", result.Status);
    }

    [Fact]
    public async Task SaveProcessedMessageAsync_WhenSameMessageTwice_ReturnsDuplicate()
    {
        var repository = new ReconciliationRepository(
            _configuration,
            NullLogger<ReconciliationRepository>.Instance);

        var messageId = "INT-DUP-" + Guid.NewGuid();

        var message = new ReconciliationMessage
        {
            MessageId = messageId,
            CorrelationId = "INT-CORR-DUP",
            Payload = "{\"amount\":300}",
            ReceivedAtUtc = DateTime.UtcNow
        };

        var first = await repository.SaveProcessedMessageAsync(
            message,
            CancellationToken.None);

        var second = await repository.SaveProcessedMessageAsync(
            message,
            CancellationToken.None);

        Assert.Equal("PROCESSED", first.Status);
        Assert.Equal("DUPLICATE", second.Status);
        Assert.True(second.Duplicate);
    }
}