using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Polly;
using Reconciliation.Core.Interfaces;

namespace Reconciliation.Infrastructure.Policies;

public static class RetryPolicies
{
    public static IAsyncPolicy SqlDeadlockRetryPolicy(
        ILogger logger,
        IAppMetrics metrics)
    {
        return Policy
            .Handle<SqlException>(ex => ex.Number == 1205)
            .WaitAndRetryAsync(
                retryCount: 5,
                sleepDurationProvider: attempt =>
                    TimeSpan.FromMilliseconds(250 * Math.Pow(2, attempt)),
                onRetry: (exception, delay, attempt, _) =>
                {
                    metrics.IncrementRetry();
                    metrics.IncrementDeadlock();

                    logger.LogWarning(
                        exception,
                        "SQL deadlock detected. RetryAttempt={Attempt}, DelayMs={DelayMs}",
                        attempt,
                        delay.TotalMilliseconds);
                });
    }

    public static IAsyncPolicy SqlCircuitBreakerPolicy(ILogger logger)
    {
        return Policy
            .Handle<SqlException>()
            .CircuitBreakerAsync(
                exceptionsAllowedBeforeBreaking: 5,
                durationOfBreak: TimeSpan.FromSeconds(30),
                onBreak: (exception, duration) =>
                {
                    logger.LogError(
                        exception,
                        "SQL circuit breaker opened for {Seconds} seconds",
                        duration.TotalSeconds);
                },
                onReset: () =>
                {
                    logger.LogInformation("SQL circuit breaker reset");
                },
                onHalfOpen: () =>
                {
                    logger.LogWarning("SQL circuit breaker half-open");
                });
    }
}