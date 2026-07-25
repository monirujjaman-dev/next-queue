namespace NextQueue.Domain.Queues;

public enum ProcessingMode : byte
{
    AtLeastOnce = 1,
    TransactionalSameDatabase = 2
}

public enum QueueItemStatus : byte
{
    Pending = 1,
    Processing = 2,
    Succeeded = 3,
    DeadLettered = 4,
    Cancelled = 5
}

public enum QueueAttemptStatus : byte
{
    Processing = 1,
    Succeeded = 2,
    Failed = 3,
    Abandoned = 4
}

public enum BackoffStrategy : byte
{
    Fixed = 1,
    Linear = 2,
    Exponential = 3
}

public enum InboxStatus : byte
{
    Received = 1,
    Enqueued = 2,
    Rejected = 3
}
