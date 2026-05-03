using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Reconciliation.Core.Interfaces;
using Reconciliation.Core.Models;
using System.Data;

namespace Reconciliation.Persistence.Repositories;

public sealed class ReconciliationRepository : IReconciliationRepository
{
    private readonly string _connectionString;
    private readonly ILogger<ReconciliationRepository> _logger;

    public ReconciliationRepository(
        IConfiguration configuration,
        ILogger<ReconciliationRepository> logger)
    {
        _connectionString =
            configuration.GetConnectionString("SqlServer")
            ?? throw new InvalidOperationException("SqlServer connection string is missing.");

        _logger = logger;
    }

    public async Task<ProcessingResult> SaveProcessedMessageAsync(
        ReconciliationMessage message,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var transaction =
            (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            await using var command = new SqlCommand(
                "dbo.usp_SaveReconciliationEntry",
                connection,
                transaction);

            command.CommandType = CommandType.StoredProcedure;

            command.Parameters.AddWithValue("@MessageId", message.MessageId);
            command.Parameters.AddWithValue("@CorrelationId", message.CorrelationId);
            command.Parameters.AddWithValue("@Payload", message.Payload);
            command.Parameters.AddWithValue("@ReceivedAtUtc", message.ReceivedAtUtc);

            var resultStatus = new SqlParameter("@ResultStatus", SqlDbType.NVarChar, 30)
            {
                Direction = ParameterDirection.Output
            };

            command.Parameters.Add(resultStatus);

            await command.ExecuteNonQueryAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            var status = resultStatus.Value?.ToString();

            if (string.Equals(status, "DUPLICATE", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning(
                    "Duplicate reconciliation message ignored. MessageId={MessageId}",
                    message.MessageId);

                return ProcessingResult.DuplicateMessage();
            }

            return ProcessingResult.Processed();
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task MarkFailedAsync(
        ReconciliationMessage message,
        string errorMessage,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        const string sql = """
            INSERT INTO dbo.ReconciliationFailures
            (
                MessageId,
                CorrelationId,
                Payload,
                ErrorMessage,
                FailedAtUtc
            )
            VALUES
            (
                @MessageId,
                @CorrelationId,
                @Payload,
                @ErrorMessage,
                SYSUTCDATETIME()
            );
            """;

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.AddWithValue("@MessageId", message.MessageId);
        command.Parameters.AddWithValue("@CorrelationId", message.CorrelationId);
        command.Parameters.AddWithValue("@Payload", message.Payload);
        command.Parameters.AddWithValue("@ErrorMessage", errorMessage);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}