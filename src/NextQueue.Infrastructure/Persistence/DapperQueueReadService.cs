using System.Text;
using Dapper;
using NextQueue.Application.Abstractions;
using NextQueue.Domain.Queues;

namespace NextQueue.Infrastructure.Persistence;

internal sealed class DapperQueueReadService(SqlConnectionFactory connectionFactory)
    : IQueueReadService
{
    private const string DashboardTotalsSql = """
        SELECT
            COALESCE(CONVERT(bigint, SUM(CASE WHEN STATUS = 1 THEN 1 ELSE 0 END)), 0) AS Pending,
            COALESCE(CONVERT(bigint, SUM(CASE WHEN STATUS = 2 THEN 1 ELSE 0 END)), 0) AS Processing,
            COALESCE(CONVERT(bigint, SUM(CASE WHEN STATUS = 3 AND COMPLETED_AT_UTC >= DATEADD(HOUR, -24, SYSUTCDATETIME()) THEN 1 ELSE 0 END)), 0) AS SucceededLast24Hours,
            COALESCE(CONVERT(bigint, SUM(CASE WHEN STATUS = 4 AND COMPLETED_AT_UTC >= DATEADD(HOUR, -24, SYSUTCDATETIME()) THEN 1 ELSE 0 END)), 0) AS FailedLast24Hours,
            COALESCE(CONVERT(bigint, SUM(CASE WHEN STATUS = 4 THEN 1 ELSE 0 END)), 0) AS DeadLettered
        FROM NQ.QUEUE_ITEM;
        """;

    private const string WorkerHealthSql = """
        SELECT
            COALESCE(SUM(CASE WHEN LAST_HEARTBEAT_AT_UTC >= DATEADD(SECOND, -30, SYSUTCDATETIME()) THEN 1 ELSE 0 END), 0) AS HealthyWorkers,
            COALESCE(SUM(CASE WHEN LAST_HEARTBEAT_AT_UTC < DATEADD(SECOND, -30, SYSUTCDATETIME()) AND STOPPED_AT_UTC IS NULL THEN 1 ELSE 0 END), 0) AS StaleWorkers
        FROM NQ.WORKER_INSTANCE;
        """;

    private const string QueueHealthSql = """
        SELECT
            QueueName AS Name, IsPaused, Pending, Processing, DeadLettered,
            SuccessRate, AverageDurationMilliseconds
        FROM NQ.VW_QUEUE_HEALTH
        ORDER BY QueueName;
        """;

    private const string ThroughputSql = """
        SELECT
            BucketStartUtc,
            CONVERT(bigint, SUM(Enqueued)) AS Enqueued,
            CONVERT(bigint, SUM(Succeeded)) AS Succeeded,
            CONVERT(bigint, SUM(Failed)) AS Failed
        FROM NQ.VW_QUEUE_THROUGHPUT
        WHERE BucketStartUtc >= DATEADD(HOUR, -12, SYSUTCDATETIME())
        GROUP BY BucketStartUtc
        ORDER BY BucketStartUtc;
        """;

    public async Task<DashboardSummary> GetDashboardAsync(CancellationToken cancellationToken)
    {
        await using var connection = connectionFactory.Create();
        var command = new CommandDefinition(
            DashboardTotalsSql + WorkerHealthSql + QueueHealthSql + ThroughputSql,
            cancellationToken: cancellationToken);
        using var grid = await connection.QueryMultipleAsync(command);
        var totals = await grid.ReadSingleAsync<DashboardTotals>();
        var workers = await grid.ReadSingleAsync<WorkerHealth>();
        var queues = (await grid.ReadAsync<QueueHealth>()).ToList();
        var throughput = (await grid.ReadAsync<ThroughputPoint>()).ToList();

        return new DashboardSummary(
            totals.Pending,
            totals.Processing,
            totals.SucceededLast24Hours,
            totals.FailedLast24Hours,
            totals.DeadLettered,
            workers.HealthyWorkers,
            workers.StaleWorkers,
            queues,
            throughput);
    }

    public async Task<DashboardTotals> GetDashboardTotalsAsync(
        CancellationToken cancellationToken)
    {
        await using var connection = connectionFactory.Create();
        return await connection.QuerySingleAsync<DashboardTotals>(
            new CommandDefinition(
                DashboardTotalsSql,
                cancellationToken: cancellationToken));
    }

    public async Task<WorkerHealth> GetWorkerHealthAsync(
        CancellationToken cancellationToken)
    {
        await using var connection = connectionFactory.Create();
        return await connection.QuerySingleAsync<WorkerHealth>(
            new CommandDefinition(
                WorkerHealthSql,
                cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<QueueHealth>> GetQueueHealthAsync(
        CancellationToken cancellationToken)
    {
        await using var connection = connectionFactory.Create();
        return (await connection.QueryAsync<QueueHealth>(
            new CommandDefinition(
                QueueHealthSql,
                cancellationToken: cancellationToken))).ToList();
    }

    public async Task<IReadOnlyList<ThroughputPoint>> GetThroughputAsync(
        CancellationToken cancellationToken)
    {
        await using var connection = connectionFactory.Create();
        return (await connection.QueryAsync<ThroughputPoint>(
            new CommandDefinition(
                ThroughputSql,
                cancellationToken: cancellationToken))).ToList();
    }

    public async Task<PagedResult<QueueItemSummary>> SearchItemsAsync(
        QueueItemSearch search,
        CancellationToken cancellationToken)
    {
        var sql = new StringBuilder("""
            SELECT TOP (@TAKE)
                qi.ID AS Id, qi.PUBLIC_ID AS PublicId, q.NAME AS QueueName,
                qi.MESSAGE_TYPE AS MessageType, qi.STATUS AS Status,
                qi.ATTEMPT_COUNT AS AttemptCount, qi.PRIORITY AS Priority,
                qi.ENQUEUED_AT_UTC AS EnqueuedAtUtc, qi.AVAILABLE_AT_UTC AS AvailableAtUtc,
                qi.COMPLETED_AT_UTC AS CompletedAtUtc, qi.CORRELATION_ID AS CorrelationId
            FROM NQ.QUEUE_ITEM qi
            INNER JOIN NQ.QUEUE_DEFINITION q ON q.ID = qi.QUEUE_DEFINITION_ID
            WHERE 1 = 1
            """);
        var parameters = new DynamicParameters(new { TAKE = Math.Clamp(search.Take, 1, 200) });
        if (!string.IsNullOrWhiteSpace(search.QueueName))
        {
            sql.AppendLine("AND q.NAME = @QUEUE_NAME");
            parameters.Add("QUEUE_NAME", QueueDefinition.NormalizeName(search.QueueName));
        }
        if (search.Status.HasValue)
        {
            sql.AppendLine("AND qi.STATUS = @STATUS");
            parameters.Add("STATUS", (byte)search.Status.Value);
        }
        if (!string.IsNullOrWhiteSpace(search.MessageType))
        {
            sql.AppendLine("AND qi.MESSAGE_TYPE = @MESSAGE_TYPE");
            parameters.Add("MESSAGE_TYPE", search.MessageType.Trim().ToUpperInvariant());
        }
        if (!string.IsNullOrWhiteSpace(search.CorrelationId))
        {
            sql.AppendLine("AND qi.CORRELATION_ID = @CORRELATION_ID");
            parameters.Add("CORRELATION_ID", search.CorrelationId.Trim());
        }
        if (search.FromUtc.HasValue)
        {
            sql.AppendLine("AND qi.ENQUEUED_AT_UTC >= @FROM_UTC");
            parameters.Add("FROM_UTC", search.FromUtc.Value);
        }
        if (search.ToUtc.HasValue)
        {
            sql.AppendLine("AND qi.ENQUEUED_AT_UTC < @TO_UTC");
            parameters.Add("TO_UTC", search.ToUtc.Value);
        }
        if (search.BeforeId.HasValue)
        {
            sql.AppendLine("AND qi.ID < @BEFORE_ID");
            parameters.Add("BEFORE_ID", search.BeforeId.Value);
        }
        sql.AppendLine("ORDER BY qi.ID DESC;");

        await using var connection = connectionFactory.Create();
        var command = new CommandDefinition(
            sql.ToString(), parameters, cancellationToken: cancellationToken);
        var rows = (await connection.QueryAsync<QueueItemSummary>(command)).ToList();
        return new PagedResult<QueueItemSummary>(rows, rows.Count == search.Take ? rows[^1].Id : null);
    }

    public async Task<QueueItemDetail?> GetItemAsync(
        Guid publicId,
        bool includePayload,
        CancellationToken cancellationToken)
    {
        var payloadExpression = includePayload ? "qi.PAYLOAD" : "CAST(NULL AS nvarchar(max))";
        var sql = $"""
            SELECT
                qi.ID AS Id, qi.PUBLIC_ID AS PublicId, q.NAME AS QueueName,
                qi.MESSAGE_TYPE AS MessageType, qi.STATUS AS Status,
                qi.ATTEMPT_COUNT AS AttemptCount, qi.PRIORITY AS Priority,
                qi.ENQUEUED_AT_UTC AS EnqueuedAtUtc, qi.AVAILABLE_AT_UTC AS AvailableAtUtc,
                qi.COMPLETED_AT_UTC AS CompletedAtUtc, qi.CORRELATION_ID AS CorrelationId,
                qi.SCHEMA_VERSION AS SchemaVersion,
                {payloadExpression} AS Payload, qi.IDEMPOTENCY_KEY AS IdempotencyKey,
                qi.LAST_ERROR_CODE AS LastErrorCode, qi.LAST_ERROR_MESSAGE AS LastErrorMessage,
                qi.WORKER_INSTANCE_ID AS WorkerInstanceId, qi.LEASE_EXPIRES_AT_UTC AS LeaseExpiresAtUtc,
                qi.LEASE_GENERATION AS LeaseGeneration, qi.REPLAY_OF_QUEUE_ITEM_ID AS ReplayOfQueueItemId,
                qi.ROW_VERSION AS RowVersion
            FROM NQ.QUEUE_ITEM qi
            INNER JOIN NQ.QUEUE_DEFINITION q ON q.ID = qi.QUEUE_DEFINITION_ID
            WHERE qi.PUBLIC_ID = @PUBLIC_ID;

            SELECT a.ATTEMPT_NUMBER AS AttemptNumber, a.STATUS AS Status,
                COALESCE(w.NAME, CONVERT(varchar(36), a.WORKER_INSTANCE_ID)) AS Worker,
                a.STARTED_AT_UTC AS StartedAtUtc, a.COMPLETED_AT_UTC AS CompletedAtUtc,
                a.DURATION_MILLISECONDS AS DurationMilliseconds,
                a.ERROR_CODE AS ErrorCode, a.ERROR_MESSAGE AS ErrorMessage
            FROM NQ.QUEUE_ITEM_ATTEMPT a
            LEFT JOIN NQ.WORKER_INSTANCE w ON w.ID = a.WORKER_INSTANCE_ID
            INNER JOIN NQ.QUEUE_ITEM qi ON qi.ID = a.QUEUE_ITEM_ID
            WHERE qi.PUBLIC_ID = @PUBLIC_ID ORDER BY a.ATTEMPT_NUMBER;
            """;

        await using var connection = connectionFactory.Create();
        var command = new CommandDefinition(
            sql,
            new { PUBLIC_ID = publicId },
            cancellationToken: cancellationToken);
        using var grid = await connection.QueryMultipleAsync(command);
        var row = await grid.ReadSingleOrDefaultAsync<QueueItemDetailRow>();
        if (row is null) return null;
        var attempts = (await grid.ReadAsync<AttemptDetail>()).ToList();
        return new QueueItemDetail(
            new QueueItemSummary(
                row.Id, row.PublicId, row.QueueName, row.MessageType,
                row.Status, row.AttemptCount, row.Priority, row.EnqueuedAtUtc,
                row.AvailableAtUtc, row.CompletedAtUtc, row.CorrelationId),
            row.SchemaVersion,
            row.Payload,
            row.IdempotencyKey,
            row.LastErrorCode,
            row.LastErrorMessage,
            row.WorkerInstanceId,
            row.LeaseExpiresAtUtc,
            row.LeaseGeneration,
            row.ReplayOfQueueItemId,
            Convert.ToBase64String(row.RowVersion),
            attempts);
    }

    public async Task<IReadOnlyList<WorkerSummary>> GetWorkersAsync(
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT ID AS Id, NAME AS Name, MACHINE_NAME AS MachineName, VERSION AS Version,
                MAX_CONCURRENCY AS MaxConcurrency, ACTIVE_COUNT AS ActiveCount,
                STARTED_AT_UTC AS StartedAtUtc, LAST_HEARTBEAT_AT_UTC AS LastHeartbeatAtUtc,
                CAST(CASE WHEN LAST_HEARTBEAT_AT_UTC < DATEADD(SECOND, -30, SYSUTCDATETIME())
                    THEN 1 ELSE 0 END AS bit) AS IsStale
            FROM NQ.WORKER_INSTANCE ORDER BY LAST_HEARTBEAT_AT_UTC DESC;
            """;
        await using var connection = connectionFactory.Create();
        return (await connection.QueryAsync<WorkerSummary>(
            new CommandDefinition(sql, cancellationToken: cancellationToken))).ToList();
    }

    public async Task<IReadOnlyList<AuditEntry>> GetAuditLogAsync(
        int take,
        long? beforeId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (@TAKE) ID AS Id, ACTOR_NAME AS ActorName, ACTION AS Action,
                ENTITY_TYPE AS EntityType, ENTITY_ID AS EntityId, CORRELATION_ID AS CorrelationId,
                IP_ADDRESS AS IpAddress, OCCURRED_AT_UTC AS OccurredAtUtc
            FROM AUDIT.AUDIT_LOG
            WHERE (@BEFORE_ID IS NULL OR ID < @BEFORE_ID)
            ORDER BY ID DESC;
            """;
        await using var connection = connectionFactory.Create();
        return (await connection.QueryAsync<AuditEntry>(new CommandDefinition(
            sql,
            new { TAKE = Math.Clamp(take, 1, 200), BEFORE_ID = beforeId },
            cancellationToken: cancellationToken))).ToList();
    }

    public async Task<AuditLogDetail?> GetAuditLogDetailAsync(
        long id,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT ID AS Id, USER_ID AS UserId, ACTOR_NAME AS ActorName, ACTION AS Action,
                ENTITY_TYPE AS EntityType, ENTITY_ID AS EntityId, BEFORE_JSON AS BeforeJson,
                AFTER_JSON AS AfterJson, CORRELATION_ID AS CorrelationId, TRACE_ID AS TraceId,
                IP_ADDRESS AS IpAddress, OCCURRED_AT_UTC AS OccurredAtUtc
            FROM AUDIT.AUDIT_LOG
            WHERE ID = @ID;
            """;
        await using var connection = connectionFactory.Create();
        return await connection.QuerySingleOrDefaultAsync<AuditLogDetail>(
            new CommandDefinition(
                sql,
                new { ID = id },
                cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<UserEventEntry>> GetUserEventsAsync(
        int take,
        long? beforeId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (@TAKE) ID AS Id, EVENT_TYPE AS EventType, IS_SUCCESSFUL AS IsSuccessful,
                DETAIL AS Detail, IP_ADDRESS AS IpAddress, OCCURRED_AT_UTC AS OccurredAtUtc
            FROM AUDIT.USER_EVENT_LOG
            WHERE (@BEFORE_ID IS NULL OR ID < @BEFORE_ID)
            ORDER BY ID DESC;
            """;
        await using var connection = connectionFactory.Create();
        return (await connection.QueryAsync<UserEventEntry>(new CommandDefinition(
            sql,
            new { TAKE = Math.Clamp(take, 1, 200), BEFORE_ID = beforeId },
            cancellationToken: cancellationToken))).ToList();
    }

    private sealed class QueueItemDetailRow
    {
        public long Id { get; init; }
        public Guid PublicId { get; init; }
        public string QueueName { get; init; } = string.Empty;
        public string MessageType { get; init; } = string.Empty;
        public int SchemaVersion { get; init; }
        public QueueItemStatus Status { get; init; }
        public int AttemptCount { get; init; }
        public short Priority { get; init; }
        public DateTime EnqueuedAtUtc { get; init; }
        public DateTime AvailableAtUtc { get; init; }
        public DateTime? CompletedAtUtc { get; init; }
        public string? CorrelationId { get; init; }
        public string? Payload { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
        public string? LastErrorCode { get; init; }
        public string? LastErrorMessage { get; init; }
        public Guid? WorkerInstanceId { get; init; }
        public DateTime? LeaseExpiresAtUtc { get; init; }
        public long LeaseGeneration { get; init; }
        public long? ReplayOfQueueItemId { get; init; }
        public byte[] RowVersion { get; init; } = [];
    }
}
