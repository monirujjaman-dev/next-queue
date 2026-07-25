using System.Data.Common;
using NextQueue.Domain.Queues;

namespace NextQueue.Application.Abstractions;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    Task<T> ExecuteInTransactionAsync<T>(
        Func<DbConnection, DbTransaction, CancellationToken, Task<T>> action,
        CancellationToken cancellationToken = default);
}

public interface IQueueDefinitionRepository
{
    Task AddAsync(QueueDefinition queue, CancellationToken cancellationToken);
    Task<QueueDefinition?> FindByNameAsync(string normalizedName, CancellationToken cancellationToken);
    Task<QueueDefinition?> FindByIdAsync(int id, CancellationToken cancellationToken);
    Task<IReadOnlyList<QueueDefinition>> ListAsync(CancellationToken cancellationToken);
}

public interface IQueueDefinitionReadRepository
{
    Task<QueueDefinitionModel?> FindByNameAsync(
        string normalizedName,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<QueueDefinitionModel>> ListAsync(
        CancellationToken cancellationToken);
}

public interface IQueueOperations
{
    Task<EnqueueResult> EnqueueAsync(EnqueueEnvelope envelope, CancellationToken cancellationToken);
    Task<IReadOnlyList<ClaimedQueueItem>> ClaimBatchAsync(
        string queueName,
        Guid workerInstanceId,
        int batchSize,
        CancellationToken cancellationToken);
    Task<bool> RenewLeaseAsync(QueueLease lease, CancellationToken cancellationToken);
    Task<bool> CompleteAsync(QueueLease lease, CancellationToken cancellationToken);
    Task<bool> CompleteAsync(
        QueueLease lease,
        DbConnection connection,
        DbTransaction transaction,
        CancellationToken cancellationToken);
    Task<bool> FailAsync(QueueLease lease, QueueFailure failure, CancellationToken cancellationToken);
    Task<bool> RequestCancellationAsync(Guid publicId, CancellationToken cancellationToken);
    Task<QueueItemUpdateOutcome> UpdatePendingAsync(
        PendingQueueItemUpdate update,
        CancellationToken cancellationToken);
    Task<Guid?> ReplayDeadLetterAsync(Guid publicId, string actor, CancellationToken cancellationToken);
    Task<int> RecoverExpiredLeasesAsync(CancellationToken cancellationToken);
    Task HeartbeatWorkerAsync(WorkerHeartbeat heartbeat, CancellationToken cancellationToken);
}

public interface IQueueReadService
{
    Task<DashboardSummary> GetDashboardAsync(CancellationToken cancellationToken);
    Task<DashboardTotals> GetDashboardTotalsAsync(CancellationToken cancellationToken);
    Task<WorkerHealth> GetWorkerHealthAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<QueueHealth>> GetQueueHealthAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<ThroughputPoint>> GetThroughputAsync(CancellationToken cancellationToken);
    Task<PagedResult<QueueItemSummary>> SearchItemsAsync(
        QueueItemSearch search,
        CancellationToken cancellationToken);
    Task<QueueItemDetail?> GetItemAsync(Guid publicId, bool includePayload, CancellationToken cancellationToken);
    Task<IReadOnlyList<WorkerSummary>> GetWorkersAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<AuditEntry>> GetAuditLogAsync(int take, long? beforeId, CancellationToken cancellationToken);
    Task<AuditLogDetail?> GetAuditLogDetailAsync(long id, CancellationToken cancellationToken);
    Task<IReadOnlyList<UserEventEntry>> GetUserEventsAsync(int take, long? beforeId, CancellationToken cancellationToken);
}

public interface ICurrentActor
{
    Guid? UserId { get; }
    string Name { get; }
    string? CorrelationId { get; }
    string? TraceId { get; }
    string? IpAddress { get; }
}

public interface IApiClientService
{
    Task<IReadOnlyList<ApiClientSummary>> ListAsync(CancellationToken cancellationToken);
    Task<ApiClientCredential> CreateAsync(
        string name,
        IReadOnlyCollection<string> queueNames,
        DateTime? expiresAtUtc,
        CancellationToken cancellationToken);
    Task<ApiClientCredential?> RotateAsync(
        Guid clientId,
        DateTime? expiresAtUtc,
        CancellationToken cancellationToken);
    Task<ApiClientSummary?> UpdateQueueScopesAsync(
        Guid clientId,
        IReadOnlyCollection<string> queueNames,
        string expectedRowVersion,
        CancellationToken cancellationToken);
    Task<bool> DisableAsync(Guid clientId, CancellationToken cancellationToken);
    Task<ApiClientPrincipal?> AuthenticateAsync(
        string apiKey,
        string queueName,
        bool requiresEnqueue,
        CancellationToken cancellationToken);
}

public sealed record ApiClientCredential(
    Guid ClientId,
    string Name,
    string ApiKey,
    DateTime? ExpiresAtUtc);

public sealed record ApiClientSummary(
    Guid ClientId,
    string Name,
    string KeyPrefix,
    bool IsEnabled,
    DateTime? ExpiresAtUtc,
    DateTime? LastUsedAtUtc,
    DateTime CreatedAtUtc,
    IReadOnlyList<string> QueueNames,
    string RowVersion);

public sealed record ApiClientPrincipal(Guid ClientId, string Name);

public sealed record EnqueueEnvelope(
    Guid ProducerId,
    string QueueName,
    string MessageType,
    int SchemaVersion,
    string Payload,
    string IdempotencyKey,
    string? CorrelationId,
    short Priority,
    DateTime AvailableAtUtc);

public sealed record EnqueueResult(
    Guid QueueItemId,
    QueueItemStatus Status,
    bool IsDuplicate,
    DateTime EnqueuedAtUtc);

public sealed record ClaimedQueueItem(
    long ItemId,
    Guid PublicId,
    string QueueName,
    ProcessingMode ProcessingMode,
    string MessageType,
    int SchemaVersion,
    string Payload,
    string IdempotencyKey,
    string? CorrelationId,
    int Attempt,
    Guid WorkerInstanceId,
    Guid LockToken,
    long LeaseGeneration,
    DateTime EnqueuedAtUtc,
    DateTime ClaimedAtUtc,
    DateTime LeaseExpiresAtUtc,
    int LeaseSeconds,
    int HeartbeatSeconds);

public sealed record QueueLease(
    long ItemId,
    Guid WorkerInstanceId,
    Guid LockToken,
    long LeaseGeneration,
    int LeaseSeconds);

public sealed record QueueFailure(
    string Code,
    string Message,
    string? Detail,
    bool IsPermanent,
    DateTime FailedAtUtc);

public enum QueueItemUpdateOutcome
{
    NotFound = 0,
    Updated = 1,
    NotPending = 2,
    ConcurrencyConflict = 3
}

public sealed record PendingQueueItemUpdate(
    Guid PublicId,
    byte[] ExpectedRowVersion,
    string Payload,
    string? CorrelationId,
    short Priority,
    DateTime AvailableAtUtc,
    Guid? UserId,
    string ActorName,
    string? AuditCorrelationId,
    string? TraceId,
    string? IpAddress);

public sealed record WorkerHeartbeat(
    Guid WorkerInstanceId,
    string Name,
    string MachineName,
    string Version,
    int MaxConcurrency,
    int ActiveCount,
    DateTime HeartbeatAtUtc);
