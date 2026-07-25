using NextQueue.Domain.Queues;

namespace NextQueue.Application.Abstractions;

public sealed record QueueDefinitionModel(
    int Id,
    string Name,
    string DisplayName,
    string? Description,
    ProcessingMode ProcessingMode,
    bool IsEnabled,
    bool IsPaused,
    int MaxConcurrency,
    int BatchSize,
    int LeaseSeconds,
    int HeartbeatSeconds,
    int MaxAttempts,
    BackoffStrategy BackoffStrategy,
    int InitialRetryDelaySeconds,
    int MaximumRetryDelaySeconds,
    int PayloadLimitBytes,
    int HotRetentionDays,
    int ArchiveRetentionDays,
    string RowVersion);

public sealed record DashboardSummary(
    long Pending,
    long Processing,
    long SucceededLast24Hours,
    long FailedLast24Hours,
    long DeadLettered,
    int HealthyWorkers,
    int StaleWorkers,
    IReadOnlyList<QueueHealth> Queues,
    IReadOnlyList<ThroughputPoint> Throughput);

public sealed class DashboardTotals
{
    public long Pending { get; set; }
    public long Processing { get; set; }
    public long SucceededLast24Hours { get; set; }
    public long FailedLast24Hours { get; set; }
    public long DeadLettered { get; set; }
}

public sealed class WorkerHealth
{
    public int HealthyWorkers { get; set; }
    public int StaleWorkers { get; set; }
}

public sealed class QueueHealth
{
    public string Name { get; set; } = string.Empty;
    public bool IsPaused { get; set;  }
    public long Pending { get; set;  }
    public long Processing { get; set;  }
    public long DeadLettered { get; set;  }
    public double SuccessRate { get; set;  }
    public double AverageDurationMilliseconds { get; set;  }
}

public sealed class ThroughputPoint
{
    public DateTime BucketStartUtc { get; set; }
    public long Enqueued { get; set; }
    public long Succeeded { get; set; }
    public long Failed { get; set; }
}

public sealed record QueueItemSearch(
    string? QueueName,
    QueueItemStatus? Status,
    string? MessageType,
    string? CorrelationId,
    DateTime? FromUtc,
    DateTime? ToUtc,
    long? BeforeId,
    int Take = 50);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, long? NextCursor);

public sealed record QueueItemSummary(
    long Id,
    Guid PublicId,
    string QueueName,
    string MessageType,
    QueueItemStatus Status,
    int AttemptCount,
    short Priority,
    DateTime EnqueuedAtUtc,
    DateTime AvailableAtUtc,
    DateTime? CompletedAtUtc,
    string? CorrelationId);

public sealed record QueueItemDetail(
    QueueItemSummary Item,
    int SchemaVersion,
    string? Payload,
    string IdempotencyKey,
    string? LastErrorCode,
    string? LastErrorMessage,
    Guid? WorkerInstanceId,
    DateTime? LeaseExpiresAtUtc,
    long LeaseGeneration,
    long? ReplayOfQueueItemId,
    string RowVersion,
    IReadOnlyList<AttemptDetail> Attempts);

public sealed record AttemptDetail(
    int AttemptNumber,
    QueueAttemptStatus Status,
    string Worker,
    DateTime StartedAtUtc,
    DateTime? CompletedAtUtc,
    long? DurationMilliseconds,
    string? ErrorCode,
    string? ErrorMessage);

public sealed record WorkerSummary(
    Guid Id,
    string Name,
    string MachineName,
    string Version,
    int MaxConcurrency,
    int ActiveCount,
    DateTime StartedAtUtc,
    DateTime LastHeartbeatAtUtc,
    bool IsStale);

public sealed record AuditEntry(
    long Id,
    string ActorName,
    string Action,
    string EntityType,
    string? EntityId,
    string? CorrelationId,
    string? IpAddress,
    DateTime OccurredAtUtc);

public sealed class AuditLogDetail
{
    public long Id { get; set; }
    public Guid? UserId { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string? EntityId { get; set; }
    public string? BeforeJson { get; set; }
    public string? AfterJson { get; set; }
    public string? CorrelationId { get; set; }
    public string? TraceId { get; set; }
    public string? IpAddress { get; set; }
    public DateTime OccurredAtUtc { get; set; }
}

public sealed record UserEventEntry(
    long Id,
    string EventType,
    bool IsSuccessful,
    string? Detail,
    string? IpAddress,
    DateTime OccurredAtUtc);
