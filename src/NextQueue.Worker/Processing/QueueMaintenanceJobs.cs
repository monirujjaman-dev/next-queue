using System.Data;
using Dapper;
using NextQueue.Application.Abstractions;
using NextQueue.Infrastructure.Persistence;
using TickerQ.Utilities.Base;

namespace NextQueue.Worker.Processing;

public sealed class QueueMaintenanceJobs(
    IQueueOperations queueOperations,
    SqlConnectionFactory connectionFactory,
    ILogger<QueueMaintenanceJobs> logger)
{
    [TickerFunction(
        "RECOVER_EXPIRED_LEASES",
        cronExpression: "0 * * * * *",
        maxConcurrency: 1)]
    public async Task RecoverExpiredLeases(
        TickerFunctionContext context,
        CancellationToken cancellationToken)
    {
        var count = await queueOperations.RecoverExpiredLeasesAsync(cancellationToken);
        if (count > 0) logger.LogWarning("Recovered {Count} expired queue leases", count);
    }

    [TickerFunction(
        "ROLLUP_QUEUE_METRICS",
        cronExpression: "15 * * * * *",
        maxConcurrency: 1)]
    public Task RollupMetrics(
        TickerFunctionContext context,
        CancellationToken cancellationToken) =>
        ExecuteProcedureAsync("[NQ].[USP_QUEUE_METRICS_ROLLUP]", cancellationToken);

    [TickerFunction(
        "ARCHIVE_TERMINAL_ITEMS",
        cronExpression: "0 5 * * * *",
        maxConcurrency: 1)]
    public Task ArchiveTerminalItems(
        TickerFunctionContext context,
        CancellationToken cancellationToken) =>
        ExecuteProcedureAsync("[NQ].[USP_QUEUE_ITEM_ARCHIVE]", cancellationToken);

    [TickerFunction(
        "PURGE_EXPIRED_ARCHIVE",
        cronExpression: "0 30 2 * * *",
        maxConcurrency: 1)]
    public Task PurgeExpiredArchive(
        TickerFunctionContext context,
        CancellationToken cancellationToken) =>
        ExecuteProcedureAsync("[NQ].[USP_QUEUE_ARCHIVE_PURGE]", cancellationToken);

    private async Task ExecuteProcedureAsync(
        string procedure,
        CancellationToken cancellationToken)
    {
        await using var connection = connectionFactory.Create();
        await connection.ExecuteAsync(new CommandDefinition(
            procedure,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken));
    }
}
