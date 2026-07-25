using NextQueue.Domain.Common;

namespace NextQueue.Domain.Operations;

public sealed class WorkerInstance : Entity<Guid>
{
    private WorkerInstance() { }
    public string Name { get; private set; } = string.Empty;
    public string MachineName { get; private set; } = string.Empty;
    public string Version { get; private set; } = string.Empty;
    public int MaxConcurrency { get; private set; }
    public int ActiveCount { get; private set; }
    public DateTime StartedAtUtc { get; private set; }
    public DateTime LastHeartbeatAtUtc { get; private set; }
    public DateTime? StoppedAtUtc { get; private set; }
}

public sealed class QueueMetric : Entity<long>
{
    private QueueMetric() { }
    public int QueueDefinitionId { get; private set; }
    public DateTime BucketStartUtc { get; private set; }
    public int EnqueuedCount { get; private set; }
    public int SucceededCount { get; private set; }
    public int FailedCount { get; private set; }
    public int DeadLetteredCount { get; private set; }
    public long TotalDurationMilliseconds { get; private set; }
}

public sealed class ApiClient : AuditableEntity<Guid>
{
    private ApiClient() { }
    public string Name { get; private set; } = string.Empty;
    public string KeyPrefix { get; private set; } = string.Empty;
    public byte[] SecretHash { get; private set; } = [];
    public bool IsEnabled { get; private set; }
    public DateTime? ExpiresAtUtc { get; private set; }
    public DateTime? LastUsedAtUtc { get; private set; }
    public ICollection<ApiClientQueueScope> QueueScopes { get; private set; } = [];

    public static ApiClient Create(
        Guid id,
        string name,
        string keyPrefix,
        byte[] secretHash,
        DateTime? expiresAtUtc,
        DateTime utcNow) =>
        new()
        {
            Id = id,
            Name = name.Trim(),
            KeyPrefix = keyPrefix,
            SecretHash = secretHash,
            IsEnabled = true,
            ExpiresAtUtc = expiresAtUtc,
            CreatedAtUtc = utcNow,
            UpdatedAtUtc = utcNow
        };

    public void MarkUsed(DateTime utcNow) => LastUsedAtUtc = utcNow;
    public void Disable(DateTime utcNow)
    {
        IsEnabled = false;
        UpdatedAtUtc = utcNow;
    }

    public void ReplaceQueueScopes(
        IEnumerable<int> queueDefinitionIds,
        DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(queueDefinitionIds);
        var requestedIds = queueDefinitionIds.ToHashSet();
        if (requestedIds.Count == 0)
            throw new ArgumentException(
                "An API client must be allowed to access at least one queue.",
                nameof(queueDefinitionIds));

        foreach (var scope in QueueScopes
                     .Where(scope => !requestedIds.Contains(scope.QueueDefinitionId))
                     .ToArray())
            QueueScopes.Remove(scope);

        var existingIds = QueueScopes
            .Select(scope => scope.QueueDefinitionId)
            .ToHashSet();
        foreach (var queueDefinitionId in requestedIds.Except(existingIds))
            QueueScopes.Add(ApiClientQueueScope.Create(
                Id,
                queueDefinitionId,
                canEnqueue: true,
                canRead: true));

        UpdatedAtUtc = utcNow;
    }
}

public sealed class ApiClientQueueScope : Entity<long>
{
    private ApiClientQueueScope() { }
    public Guid ApiClientId { get; private set; }
    public ApiClient ApiClient { get; private set; } = null!;
    public int QueueDefinitionId { get; private set; }
    public bool CanEnqueue { get; private set; }
    public bool CanRead { get; private set; }

    public static ApiClientQueueScope Create(
        Guid apiClientId,
        int queueDefinitionId,
        bool canEnqueue,
        bool canRead) =>
        new()
        {
            ApiClientId = apiClientId,
            QueueDefinitionId = queueDefinitionId,
            CanEnqueue = canEnqueue,
            CanRead = canRead
        };
}
