using Microsoft.Extensions.Diagnostics.HealthChecks;
using NextQueue.Infrastructure.Persistence;

namespace NextQueue.Api.Infrastructure;

internal sealed class SqlServerHealthCheck(SqlConnectionFactory connectionFactory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var connection = connectionFactory.Create();
            await connection.OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText =
                "SELECT CASE WHEN OBJECT_ID(N'NQ.QUEUE_ITEM', N'U') IS NOT NULL THEN 1 ELSE 0 END";
            var result = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
            return result == 1
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("Next Queue schema is not installed.");
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Unhealthy("SQL Server is unavailable.", exception);
        }
    }
}
