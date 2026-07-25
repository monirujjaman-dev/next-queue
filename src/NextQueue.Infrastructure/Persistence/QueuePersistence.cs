using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NextQueue.Application.Abstractions;
using NextQueue.Domain.Queues;

namespace NextQueue.Infrastructure.Persistence;

internal sealed class QueueDefinitionRepository(NextQueueDbContext dbContext)
    : IQueueDefinitionRepository
{
    public Task AddAsync(QueueDefinition queue, CancellationToken cancellationToken) =>
        dbContext.QueueDefinitions.AddAsync(queue, cancellationToken).AsTask();

    public Task<QueueDefinition?> FindByNameAsync(
        string normalizedName,
        CancellationToken cancellationToken) =>
        dbContext.QueueDefinitions.SingleOrDefaultAsync(
            x => x.Name == normalizedName, cancellationToken);

    public Task<QueueDefinition?> FindByIdAsync(int id, CancellationToken cancellationToken) =>
        dbContext.QueueDefinitions.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<QueueDefinition>> ListAsync(
        CancellationToken cancellationToken) =>
        await dbContext.QueueDefinitions
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);
}

internal sealed class QueueDefinitionReadRepository(NextQueueDbContext dbContext)
    : IQueueDefinitionReadRepository
{
    public async Task<QueueDefinitionModel?> FindByNameAsync(
        string normalizedName,
        CancellationToken cancellationToken)
    {
        var queue = await dbContext.QueueDefinitions
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Name == normalizedName,
                cancellationToken);
        return queue is null ? null : ToModel(queue);
    }

    public async Task<IReadOnlyList<QueueDefinitionModel>> ListAsync(
        CancellationToken cancellationToken)
    {
        var queues = await dbContext.QueueDefinitions
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);
        return queues.Select(ToModel).ToArray();
    }

    private static QueueDefinitionModel ToModel(QueueDefinition queue) =>
        new(
            queue.Id,
            queue.Name,
            queue.DisplayName,
            queue.Description,
            queue.ProcessingMode,
            queue.IsEnabled,
            queue.IsPaused,
            queue.MaxConcurrency,
            queue.BatchSize,
            queue.LeaseSeconds,
            queue.HeartbeatSeconds,
            queue.MaxAttempts,
            queue.BackoffStrategy,
            queue.InitialRetryDelaySeconds,
            queue.MaximumRetryDelaySeconds,
            queue.PayloadLimitBytes,
            queue.HotRetentionDays,
            queue.ArchiveRetentionDays,
            Convert.ToBase64String(queue.RowVersion));
}

internal sealed class UnitOfWork(
    NextQueueDbContext dbContext,
    SqlConnectionFactory connectionFactory) : IUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);

    public async Task<T> ExecuteInTransactionAsync<T>(
        Func<DbConnection, DbTransaction, CancellationToken, Task<T>> action,
        CancellationToken cancellationToken = default)
    {
        await using var connection = connectionFactory.Create();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            var result = await action(connection, transaction, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }
}

public sealed class SqlConnectionFactory(string connectionString)
{
    public SqlConnection Create() => new(connectionString);
}
