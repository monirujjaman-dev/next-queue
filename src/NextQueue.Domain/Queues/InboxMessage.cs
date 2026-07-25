using NextQueue.Domain.Common;

namespace NextQueue.Domain.Queues;

public sealed class InboxMessage : Entity<long>
{
    private InboxMessage() { }

    public Guid ProducerId { get; private set; }
    public string IdempotencyKey { get; private set; } = string.Empty;
    public string QueueName { get; private set; } = string.Empty;
    public string PayloadHash { get; private set; } = string.Empty;
    public InboxStatus Status { get; private set; }
    public DateTime ReceivedAtUtc { get; private set; }
    public DateTime? EnqueuedAtUtc { get; private set; }
    public string? RejectionReason { get; private set; }
    public QueueItem? QueueItem { get; private set; }
}
