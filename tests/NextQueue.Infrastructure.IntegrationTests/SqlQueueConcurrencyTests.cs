using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;

namespace NextQueue.Infrastructure.IntegrationTests;

public sealed class SqlQueueConcurrencyTests
{
    [Fact]
    public async Task ParallelWorkers_ClaimDisjointItems_AndStaleCompletionIsRejected()
    {
        var connectionString = Environment.GetEnvironmentVariable(
            "NEXTQUEUE_INTEGRATION_CONNECTION_STRING");
        if (string.IsNullOrWhiteSpace(connectionString))
            return; // CI/staging supplies an isolated, fully deployed SQL Server database.

        var queueName = $"TEST.CONCURRENCY.{Guid.NewGuid():N}";
        await using var setup = new SqlConnection(connectionString);
        await setup.OpenAsync();
        await setup.ExecuteAsync("""
            INSERT NQ.QUEUE_DEFINITION
                (NAME, DISPLAY_NAME, PROCESSING_MODE, IS_ENABLED, IS_PAUSED,
                 MAX_CONCURRENCY, BATCH_SIZE, LEASE_SECONDS, HEARTBEAT_SECONDS,
                 MAX_ATTEMPTS, BACKOFF_STRATEGY, INITIAL_RETRY_DELAY_SECONDS,
                 MAXIMUM_RETRY_DELAY_SECONDS, PAYLOAD_LIMIT_BYTES,
                 HOT_RETENTION_DAYS, ARCHIVE_RETENTION_DAYS,
                 CREATED_AT_UTC, UPDATED_AT_UTC)
                VALUES
                (@QueueName, N'Concurrency test', 1, 1, 0,
                 20, 10, 120, 30, 5, 3, 1, 60, 262144, 7, 90,
                 SYSUTCDATETIME(), SYSUTCDATETIME());
            """, new { QueueName = queueName });

        try
        {
            for (var index = 0; index < 20; index++)
            {
                await setup.QuerySingleAsync(new CommandDefinition(
                    "[NQ].[USP_QUEUE_ITEM_ENQUEUE_INTERNAL]",
                    new
                    {
                        PRODUCER_ID = Guid.NewGuid(),
                        QUEUE_NAME = queueName,
                        MESSAGE_TYPE = "SYSTEM.PROBE",
                        SCHEMA_VERSION = 1,
                        PAYLOAD = """{"message":"integration test"}""",
                        IDEMPOTENCY_KEY = Guid.NewGuid().ToString("N"),
                        CORRELATION_ID = "integration",
                        PRIORITY = 50,
                        AVAILABLE_AT_UTC = DateTime.UtcNow
                    },
                    commandType: CommandType.StoredProcedure));
            }

            var workerA = Guid.NewGuid();
            var workerB = Guid.NewGuid();
            var results = await Task.WhenAll(
                ClaimAsync(connectionString, queueName, workerA),
                ClaimAsync(connectionString, queueName, workerB));
            var allIds = results.SelectMany(x => x).Select(x => x.ItemId).ToArray();

            Assert.Equal(allIds.Length, allIds.Distinct().Count());
            Assert.Equal(20, allIds.Length);

            var first = results[0][0];
            await using var verification = new SqlConnection(connectionString);
            var staleResult = await verification.ExecuteScalarAsync<int>(new CommandDefinition(
                "[NQ].[USP_QUEUE_ITEM_COMPLETE]",
                new
                {
                    QUEUE_ITEM_ID = first.ItemId,
                    WORKER_INSTANCE_ID = first.WorkerInstanceId,
                    LOCK_TOKEN = Guid.NewGuid(),
                    LEASE_GENERATION = first.LeaseGeneration
                },
                commandType: CommandType.StoredProcedure));
            Assert.Equal(0, staleResult);
        }
        finally
        {
            await setup.ExecuteAsync("""
                DELETE a
                FROM NQ.QUEUE_ITEM_ATTEMPT a
                INNER JOIN NQ.QUEUE_ITEM qi ON qi.ID = a.QUEUE_ITEM_ID
                INNER JOIN NQ.QUEUE_DEFINITION q ON q.ID = qi.QUEUE_DEFINITION_ID
                WHERE q.NAME = @QueueName;
                DELETE qi
                FROM NQ.QUEUE_ITEM qi
                INNER JOIN NQ.QUEUE_DEFINITION q ON q.ID = qi.QUEUE_DEFINITION_ID
                WHERE q.NAME = @QueueName;
                DELETE FROM NQ.INBOX_MESSAGE WHERE QUEUE_NAME = @QueueName;
                DELETE FROM NQ.QUEUE_DEFINITION WHERE NAME = @QueueName;
                """, new { QueueName = queueName });
        }
    }

    private static async Task<List<ClaimRow>> ClaimAsync(
        string connectionString,
        string queueName,
        Guid workerId)
    {
        await using var connection = new SqlConnection(connectionString);
        var rows = await connection.QueryAsync<ClaimRow>(new CommandDefinition(
            "[NQ].[USP_QUEUE_ITEM_CLAIM_BATCH]",
            new
            {
                QUEUE_NAME = queueName,
                WORKER_INSTANCE_ID = workerId,
                BATCH_SIZE = 10
            },
            commandType: CommandType.StoredProcedure));
        return rows.ToList();
    }

    private sealed class ClaimRow
    {
        public long ItemId { get; init; }
        public Guid WorkerInstanceId { get; init; }
        public Guid LockToken { get; init; }
        public long LeaseGeneration { get; init; }
    }
}
