using Microsoft.Data.SqlClient;

namespace Reconciliation.Tests;

public class DeadlockSimulationTests
{
    private const string ConnectionString =
        "Server=localhost,1433;Database=ReconDB;User Id=sa;Password=Your_password123;TrustServerCertificate=True;";

    [Fact]
public async Task SimulateDeadlockProcedure_ShouldThrowSqlException()
{
    await using var connection = new SqlConnection(ConnectionString);
    await connection.OpenAsync();

    await using var command = new SqlCommand(
        "dbo.usp_SimulateDeadlock",
        connection);

    command.CommandType = System.Data.CommandType.StoredProcedure;

    var exception = await Assert.ThrowsAsync<SqlException>(
        async () => await command.ExecuteNonQueryAsync());

    Assert.True(
        exception.Number == 1205 || exception.Number == 35100,
        $"Expected deadlock-like error, got {exception.Number}");
}
}