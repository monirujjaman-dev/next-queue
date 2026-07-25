using System.Data.Common;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NextQueue.Application.Abstractions;

namespace NextQueue.Infrastructure.Caching;

internal sealed class CacheInvalidatingUnitOfWork(
    IUnitOfWork inner,
    HybridCache cache,
    IOptions<HybridRepositoryCacheOptions> options,
    ILogger<CacheInvalidatingUnitOfWork> logger) : IUnitOfWork
{
    private readonly HybridRepositoryCacheOptions _settings = options.Value;

    public async Task<int> SaveChangesAsync(
        CancellationToken cancellationToken = default)
    {
        var affected = await inner.SaveChangesAsync(cancellationToken);
        if (affected > 0 && _settings.Enabled)
            await InvalidateQueueDefinitionsAsync();
        return affected;
    }

    public Task<T> ExecuteInTransactionAsync<T>(
        Func<DbConnection, DbTransaction, CancellationToken, Task<T>> action,
        CancellationToken cancellationToken = default) =>
        inner.ExecuteInTransactionAsync(action, cancellationToken);

    private async Task InvalidateQueueDefinitionsAsync()
    {
        try
        {
            await cache.RemoveByTagAsync(
                QueueDefinitionCacheNames.AllTag,
                CancellationToken.None);
        }
        catch (Exception exception)
        {
            // The database commit already succeeded. A cache outage must not
            // turn a committed command into an apparent application failure.
            logger.LogWarning(
                exception,
                "Could not invalidate queue-definition repository cache");
        }
    }
}
