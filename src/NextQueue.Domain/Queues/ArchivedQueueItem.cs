using NextQueue.Domain.Common;

namespace NextQueue.Domain.Queues;

public sealed class ArchivedQueueItem : Entity<long>
{
    private ArchivedQueueItem() { }
    public Guid PublicId { get; private set; }
    public int QueueDefinitionId { get; private set; }
    public string QueueName { get; private set; } = string.Empty;
    public string MessageType { get; private set; } = string.Empty;
    public int SchemaVersion { get; private set; }
    public string Payload { get; private set; } = "{}";
    public string IdempotencyKey { get; private set; } = string.Empty;
    public string? CorrelationId { get; private set; }
    public QueueItemStatus Status { get; private set; }
    public int AttemptCount { get; private set; }
    public DateTime EnqueuedAtUtc { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public DateTime ArchivedAtUtc { get; private set; }
    public string? LastErrorCode { get; private set; }
    public string? LastErrorMessage { get; private set; }
    public long? ReplayOfQueueItemId { get; private set; }
    public ICollection<ArchivedQueueItemAttempt> Attempts { get; private set; } = [];
}

public sealed class ArchivedQueueItemAttempt : Entity<long>
{
    private ArchivedQueueItemAttempt() { }
    public long ArchivedQueueItemId { get; private set; }
    public ArchivedQueueItem ArchivedQueueItem { get; private set; } = null!;
    public int AttemptNumber { get; private set; }
    public Guid WorkerInstanceId { get; private set; }
    public QueueAttemptStatus Status { get; private set; }
    public DateTime StartedAtUtc { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public long? DurationMilliseconds { get; private set; }
    public string? ErrorCode { get; private set; }
    public string? ErrorMessage { get; private set; }
}
