using System.Data;
using System.Data.Common;
using Dapper;
using NextQueue.Application.Abstractions;
using NextQueue.Domain.Queues;

namespace NextQueue.Infrastructure.Persistence;

internal sealed class DapperQueueOperations(SqlConnectionFactory connectionFactory) : IQueueOperations
{
    public async Task<EnqueueResult> EnqueueAsync(
        EnqueueEnvelope envelope,
        CancellationToken cancellationToken)
    {
        await using var connection = connectionFactory.Create();
        var command = new CommandDefinition(
            "[NQ].[USP_QUEUE_ITEM_ENQUEUE_INTERNAL]",
            new
            {
                PRODUCER_ID = envelope.ProducerId,
                QUEUE_NAME = envelope.QueueName,
                MESSAGE_TYPE = envelope.MessageType,
                SCHEMA_VERSION = envelope.SchemaVersion,
                PAYLOAD = envelope.Payload,
                IDEMPOTENCY_KEY = envelope.IdempotencyKey,
                CORRELATION_ID = envelope.CorrelationId,
                PRIORITY = envelope.Priority,
                AVAILABLE_AT_UTC = envelope.AvailableAtUtc
            },
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        var row = await connection.QuerySingleAsync<EnqueueRow>(command);
        return new EnqueueResult(
            row.QueueItemId,
            (QueueItemStatus)row.Status,
            row.IsDuplicate,
            AsUtc(row.EnqueuedAtUtc));
    }

    public async Task<IReadOnlyList<ClaimedQueueItem>> ClaimBatchAsync(
        string queueName,
        Guid workerInstanceId,
        int batchSize,
        CancellationToken cancellationToken)
    {
        await using var connection = connectionFactory.Create();
        var command = new CommandDefinition(
            "[NQ].[USP_QUEUE_ITEM_CLAIM_BATCH]",
            new
            {
                QUEUE_NAME = queueName,
                WORKER_INSTANCE_ID = workerInstanceId,
                BATCH_SIZE = batchSize
            },
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<ClaimedRow>(command);
        return rows.Select(row => new ClaimedQueueItem(
            row.ItemId,
            row.PublicId,
            row.QueueName,
            (ProcessingMode)row.ProcessingMode,
            row.MessageType,
            row.SchemaVersion,
            row.Payload,
            row.IdempotencyKey,
            row.CorrelationId,
            row.Attempt,
            row.WorkerInstanceId,
            row.LockToken,
            row.LeaseGeneration,
            AsUtc(row.EnqueuedAtUtc),
            AsUtc(row.ClaimedAtUtc),
            AsUtc(row.LeaseExpiresAtUtc),
            row.LeaseSeconds,
            row.HeartbeatSeconds)).ToList();
    }

    public async Task<bool> RenewLeaseAsync(QueueLease lease, CancellationToken cancellationToken) =>
        await ExecuteStateChangeAsync(
            "[NQ].[USP_QUEUE_ITEM_RENEW_LEASE]",
            new
            {
                QUEUE_ITEM_ID = lease.ItemId,
                WORKER_INSTANCE_ID = lease.WorkerInstanceId,
                LOCK_TOKEN = lease.LockToken,
                LEASE_GENERATION = lease.LeaseGeneration,
                LEASE_SECONDS = lease.LeaseSeconds
            },
            cancellationToken);

    public async Task<bool> CompleteAsync(QueueLease lease, CancellationToken cancellationToken) =>
        await ExecuteStateChangeAsync(
            "[NQ].[USP_QUEUE_ITEM_COMPLETE]",
            LeaseParameters(lease),
            cancellationToken);

    public async Task<bool> CompleteAsync(
        QueueLease lease,
        DbConnection connection,
        DbTransaction transaction,
        CancellationToken cancellationToken)
    {
        var command = new CommandDefinition(
            "[NQ].[USP_QUEUE_ITEM_COMPLETE]",
            LeaseParameters(lease),
            transaction,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);
        return await connection.ExecuteScalarAsync<int>(command) == 1;
    }

    public async Task<bool> FailAsync(
        QueueLease lease,
        QueueFailure failure,
        CancellationToken cancellationToken) =>
        await ExecuteStateChangeAsync(
            "[NQ].[USP_QUEUE_ITEM_FAIL]",
            new
            {
                QUEUE_ITEM_ID = lease.ItemId,
                WORKER_INSTANCE_ID = lease.WorkerInstanceId,
                LOCK_TOKEN = lease.LockToken,
                LEASE_GENERATION = lease.LeaseGeneration,
                ERROR_CODE = failure.Code,
                ERROR_MESSAGE = failure.Message,
                ERROR_DETAIL = failure.Detail,
                IS_PERMANENT = failure.IsPermanent,
                FAILED_AT_UTC = failure.FailedAtUtc
            },
            cancellationToken);

    public async Task<bool> RequestCancellationAsync(
        Guid publicId,
        CancellationToken cancellationToken) =>
        await ExecuteStateChangeAsync(
            "[NQ].[USP_QUEUE_ITEM_REQUEST_CANCEL]",
            new { PUBLIC_ID = publicId },
            cancellationToken);

    public async Task<QueueItemUpdateOutcome> UpdatePendingAsync(
        PendingQueueItemUpdate update,
        CancellationToken cancellationToken)
    {
        await using var connection = connectionFactory.Create();
        var command = new CommandDefinition(
            "[NQ].[USP_QUEUE_ITEM_UPDATE_PENDING]",
            new
            {
                PUBLIC_ID = update.PublicId,
                EXPECTED_ROW_VERSION = update.ExpectedRowVersion,
                PAYLOAD = update.Payload,
                ITEM_CORRELATION_ID = update.CorrelationId,
                PRIORITY = update.Priority,
                AVAILABLE_AT_UTC = update.AvailableAtUtc,
                USER_ID = update.UserId,
                ACTOR_NAME = update.ActorName,
                AUDIT_CORRELATION_ID = update.AuditCorrelationId,
                TRACE_ID = update.TraceId,
                IP_ADDRESS = update.IpAddress
            },
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);
        return (QueueItemUpdateOutcome)await connection.ExecuteScalarAsync<int>(command);
    }

    public async Task<Guid?> ReplayDeadLetterAsync(
        Guid publicId,
        string actor,
        CancellationToken cancellationToken)
    {
        await using var connection = connectionFactory.Create();
        var command = new CommandDefinition(
            "[NQ].[USP_QUEUE_ITEM_REPLAY]",
            new { PUBLIC_ID = publicId, ACTOR = actor },
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);
        return await connection.ExecuteScalarAsync<Guid?>(command);
    }

    public async Task<int> RecoverExpiredLeasesAsync(CancellationToken cancellationToken)
    {
        await using var connection = connectionFactory.Create();
        var command = new CommandDefinition(
            "[NQ].[USP_QUEUE_ITEM_RECOVER_EXPIRED]",
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);
        return await connection.ExecuteScalarAsync<int>(command);
    }

    public async Task HeartbeatWorkerAsync(
        WorkerHeartbeat heartbeat,
        CancellationToken cancellationToken)
    {
        await using var connection = connectionFactory.Create();
        var command = new CommandDefinition(
            "[NQ].[USP_WORKER_HEARTBEAT]",
            new
            {
                WORKER_INSTANCE_ID = heartbeat.WorkerInstanceId,
                NAME = heartbeat.Name,
                MACHINE_NAME = heartbeat.MachineName,
                VERSION = heartbeat.Version,
                MAX_CONCURRENCY = heartbeat.MaxConcurrency,
                ACTIVE_COUNT = heartbeat.ActiveCount,
                HEARTBEAT_AT_UTC = heartbeat.HeartbeatAtUtc
            },
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);
        await connection.ExecuteAsync(command);
    }

    private async Task<bool> ExecuteStateChangeAsync(
        string procedure,
        object parameters,
        CancellationToken cancellationToken)
    {
        await using var connection = connectionFactory.Create();
        var command = new CommandDefinition(
            procedure,
            parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);
        return await connection.ExecuteScalarAsync<int>(command) == 1;
    }

    private static object LeaseParameters(QueueLease lease) => new
    {
        QUEUE_ITEM_ID = lease.ItemId,
        WORKER_INSTANCE_ID = lease.WorkerInstanceId,
        LOCK_TOKEN = lease.LockToken,
        LEASE_GENERATION = lease.LeaseGeneration
    };

    private static DateTime AsUtc(DateTime value) =>
        DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private sealed class EnqueueRow
    {
        public Guid QueueItemId { get; init; }
        public byte Status { get; init; }
        public bool IsDuplicate { get; init; }
        public DateTime EnqueuedAtUtc { get; init; }
    }

    private sealed class ClaimedRow
    {
        public long ItemId { get; init; }
        public Guid PublicId { get; init; }
        public string QueueName { get; init; } = string.Empty;
        public byte ProcessingMode { get; init; }
        public string MessageType { get; init; } = string.Empty;
        public int SchemaVersion { get; init; }
        public string Payload { get; init; } = "{}";
        public string IdempotencyKey { get; init; } = string.Empty;
        public string? CorrelationId { get; init; }
        public int Attempt { get; init; }
        public Guid WorkerInstanceId { get; init; }
        public Guid LockToken { get; init; }
        public long LeaseGeneration { get; init; }
        public DateTime EnqueuedAtUtc { get; init; }
        public DateTime ClaimedAtUtc { get; init; }
        public DateTime LeaseExpiresAtUtc { get; init; }
        public int LeaseSeconds { get; init; }
        public int HeartbeatSeconds { get; init; }
    }
}
