using NextQueue.Domain.Common;

namespace NextQueue.Domain.Auditing;

public sealed class AuditLog : Entity<long>
{
    private AuditLog() { }
    public Guid? UserId { get; private set; }
    public string ActorName { get; private set; } = string.Empty;
    public string Action { get; private set; } = string.Empty;
    public string EntityType { get; private set; } = string.Empty;
    public string? EntityId { get; private set; }
    public string? BeforeJson { get; private set; }
    public string? AfterJson { get; private set; }
    public string? CorrelationId { get; private set; }
    public string? TraceId { get; private set; }
    public string? IpAddress { get; private set; }
    public DateTime OccurredAtUtc { get; private set; }

    public static AuditLog Create(
        Guid? userId,
        string actorName,
        string action,
        string entityType,
        string? entityId,
        string? beforeJson,
        string? afterJson,
        string? correlationId,
        string? traceId,
        string? ipAddress,
        DateTime occurredAtUtc) =>
        new()
        {
            UserId = userId,
            ActorName = actorName,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            BeforeJson = beforeJson,
            AfterJson = afterJson,
            CorrelationId = correlationId,
            TraceId = traceId,
            IpAddress = ipAddress,
            OccurredAtUtc = occurredAtUtc
        };
}

public sealed class UserEventLog : Entity<long>
{
    private UserEventLog() { }
    public Guid? UserId { get; private set; }
    public string EventType { get; private set; } = string.Empty;
    public bool IsSuccessful { get; private set; }
    public string? Detail { get; private set; }
    public string? CorrelationId { get; private set; }
    public string? IpAddress { get; private set; }
    public string? UserAgent { get; private set; }
    public DateTime OccurredAtUtc { get; private set; }

    public static UserEventLog Create(
        Guid? userId,
        string eventType,
        bool isSuccessful,
        string? detail,
        string? correlationId,
        string? ipAddress,
        string? userAgent,
        DateTime occurredAtUtc) =>
        new()
        {
            UserId = userId,
            EventType = eventType,
            IsSuccessful = isSuccessful,
            Detail = detail,
            CorrelationId = correlationId,
            IpAddress = ipAddress,
            UserAgent = userAgent,
            OccurredAtUtc = occurredAtUtc
        };
}
