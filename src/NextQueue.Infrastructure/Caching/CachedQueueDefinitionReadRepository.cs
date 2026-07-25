using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Options;
using NextQueue.Application.Abstractions;
using NextQueue.Domain.Queues;

namespace NextQueue.Infrastructure.Caching;

internal sealed class CachedQueueDefinitionReadRepository(
    IQueueDefinitionReadRepository inner,
    HybridCache cache,
    IOptions<HybridRepositoryCacheOptions> options)
    : IQueueDefinitionReadRepository
{
    private readonly HybridRepositoryCacheOptions _settings = options.Value;

    public async Task<QueueDefinitionModel?> FindByNameAsync(
        string normalizedName,
        CancellationToken cancellationToken)
    {
        normalizedName = QueueDefinition.NormalizeName(normalizedName);
        if (!_settings.Enabled)
            return await inner.FindByNameAsync(normalizedName, cancellationToken);

        var values = await cache.GetOrCreateAsync<QueueDefinitionModel[]>(
            QueueDefinitionCacheNames.ByNameKey(normalizedName),
            async token =>
            {
                var value = await inner.FindByNameAsync(normalizedName, token);
                return value is null ? [] : [value];
            },
            CreateEntryOptions(),
            tags:
            [
                QueueDefinitionCacheNames.AllTag,
                QueueDefinitionCacheNames.ByNameTag(normalizedName)
            ],
            cancellationToken);
        return values.SingleOrDefault();
    }

    public async Task<IReadOnlyList<QueueDefinitionModel>> ListAsync(
        CancellationToken cancellationToken)
    {
        if (!_settings.Enabled)
            return await inner.ListAsync(cancellationToken);

        return await cache.GetOrCreateAsync<QueueDefinitionModel[]>(
            QueueDefinitionCacheNames.ListKey,
            async token => (await inner.ListAsync(token)).ToArray(),
            CreateEntryOptions(),
            tags: [QueueDefinitionCacheNames.AllTag],
            cancellationToken);
    }

    private HybridCacheEntryOptions CreateEntryOptions() =>
        new()
        {
            Expiration = TimeSpan.FromSeconds(_settings.ExpirationSeconds),
            LocalCacheExpiration =
                TimeSpan.FromSeconds(_settings.LocalExpirationSeconds)
        };
}
