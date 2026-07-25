using NextQueue.Domain.Common;

namespace NextQueue.Domain.Queues;

public sealed class QueueItem : Entity<long>
{
    private QueueItem() { }

    public Guid PublicId { get; private set; }
    public int QueueDefinitionId { get; private set; }
    public QueueDefinition QueueDefinition { get; private set; } = null!;
    public long InboxMessageId { get; private set; }
    public InboxMessage InboxMessage { get; private set; } = null!;
    public string MessageType { get; private set; } = string.Empty;
    public int SchemaVersion { get; private set; }
    public string Payload { get; private set; } = "{}";
    public string IdempotencyKey { get; private set; } = string.Empty;
    public string? CorrelationId { get; private set; }
    public short Priority { get; private set; }
    public QueueItemStatus Status { get; private set; }
    public int AttemptCount { get; private set; }
    public DateTime EnqueuedAtUtc { get; private set; }
    public DateTime AvailableAtUtc { get; private set; }
    public DateTime? ClaimedAtUtc { get; private set; }
    public DateTime? LeaseExpiresAtUtc { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public DateTime? CancellationRequestedAtUtc { get; private set; }
    public Guid? WorkerInstanceId { get; private set; }
    public Guid? LockToken { get; private set; }
    public long LeaseGeneration { get; private set; }
    public string? LastErrorCode { get; private set; }
    public string? LastErrorMessage { get; private set; }
    public long? ReplayOfQueueItemId { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
    public ICollection<QueueItemAttempt> Attempts { get; private set; } = [];

    public bool IsTerminal =>
        Status is QueueItemStatus.Succeeded or QueueItemStatus.DeadLettered or QueueItemStatus.Cancelled;

    public void RequestCancellation(DateTime utcNow)
    {
        EnsureUtc(utcNow);
        if (IsTerminal) return;

        CancellationRequestedAtUtc = utcNow;
        if (Status == QueueItemStatus.Pending)
        {
            Status = QueueItemStatus.Cancelled;
            CompletedAtUtc = utcNow;
        }
    }

    public static TimeSpan CalculateRetryDelay(
        BackoffStrategy strategy,
        int attempt,
        int initialDelaySeconds,
        int maximumDelaySeconds)
    {
        if (attempt < 1) throw new ArgumentOutOfRangeException(nameof(attempt));

        var factor = strategy switch
        {
            BackoffStrategy.Fixed => 1d,
            BackoffStrategy.Linear => attempt,
            BackoffStrategy.Exponential => Math.Pow(2, Math.Min(attempt - 1, 30)),
            _ => throw new ArgumentOutOfRangeException(nameof(strategy))
        };

        return TimeSpan.FromSeconds(Math.Min(initialDelaySeconds * factor, maximumDelaySeconds));
    }

    private static void EnsureUtc(DateTime value)
    {
        if (value.Kind != DateTimeKind.Utc)
            throw new ArgumentException("DateTime value must be UTC.");
    }
}
