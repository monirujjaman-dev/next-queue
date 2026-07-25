using NextQueue.Domain.Common;

namespace NextQueue.Domain.Queues;

public sealed class QueueItemAttempt : Entity<long>
{
    private QueueItemAttempt() { }

    public long QueueItemId { get; private set; }
    public QueueItem QueueItem { get; private set; } = null!;
    public int AttemptNumber { get; private set; }
    public Guid WorkerInstanceId { get; private set; }
    public Guid LockToken { get; private set; }
    public long LeaseGeneration { get; private set; }
    public QueueAttemptStatus Status { get; private set; }
    public DateTime StartedAtUtc { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public long? DurationMilliseconds { get; private set; }
    public string? ErrorCode { get; private set; }
    public string? ErrorMessage { get; private set; }
    public string? ErrorDetail { get; private set; }
}
