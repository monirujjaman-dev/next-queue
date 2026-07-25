namespace NextQueue.Processing.Abstractions;

public sealed record QueueExecutionContext(
    long ItemId,
    Guid PublicId,
    string QueueName,
    int Attempt,
    string? CorrelationId,
    string IdempotencyKey,
    long LeaseGeneration,
    DateTime EnqueuedAtUtc,
    DateTime ClaimedAtUtc);
