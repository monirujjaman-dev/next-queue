using System.Data.Common;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NextQueue.Application.Abstractions;
using NextQueue.Domain.Queues;
using NextQueue.Infrastructure.Caching;

namespace NextQueue.Infrastructure.IntegrationTests;

public sealed class HybridCacheRepositoryTests
{
    [Fact]
    public async Task ConcurrentReads_UseOneRepositoryFactoryCall()
    {
        await using var provider = CreateServices();
        var inner = new StubReadRepository(CreateModel("Initial"));
        var repository = new CachedQueueDefinitionReadRepository(
            inner,
            provider.GetRequiredService<HybridCache>(),
            Options.Create(CreateOptions()));

        var results = await Task.WhenAll(
            Enumerable.Range(0, 12)
                .Select(_ => repository.ListAsync(CancellationToken.None)));

        Assert.Equal(1, inner.ListCalls);
        Assert.All(
            results,
            result => Assert.Equal("Initial", Assert.Single(result).DisplayName));
    }

    [Fact]
    public async Task SuccessfulUnitOfWork_InvalidatesRepositoryEntries()
    {
        await using var provider = CreateServices();
        var cache = provider.GetRequiredService<HybridCache>();
        var inner = new StubReadRepository(CreateModel("Before"));
        var options = Options.Create(CreateOptions());
        var repository = new CachedQueueDefinitionReadRepository(
            inner,
            cache,
            options);
        var unitOfWork = new CacheInvalidatingUnitOfWork(
            new StubUnitOfWork(),
            cache,
            options,
            NullLogger<CacheInvalidatingUnitOfWork>.Instance);

        var before = await repository.FindByNameAsync(
            "ORDERS.PROCESS",
            CancellationToken.None);
        inner.Value = CreateModel("After");

        await unitOfWork.SaveChangesAsync(CancellationToken.None);
        var after = await repository.FindByNameAsync(
            "ORDERS.PROCESS",
            CancellationToken.None);

        Assert.Equal("Before", before?.DisplayName);
        Assert.Equal("After", after?.DisplayName);
        Assert.Equal(2, inner.FindCalls);
    }

    private static ServiceProvider CreateServices()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHybridCache();
        return services.BuildServiceProvider();
    }

    private static HybridRepositoryCacheOptions CreateOptions() =>
        new()
        {
            Enabled = true,
            ExpirationSeconds = 300,
            LocalExpirationSeconds = 30
        };

    private static QueueDefinitionModel CreateModel(string displayName) =>
        new(
            1,
            "ORDERS.PROCESS",
            displayName,
            null,
            ProcessingMode.AtLeastOnce,
            true,
            false,
            4,
            10,
            60,
            10,
            5,
            BackoffStrategy.Exponential,
            5,
            300,
            262_144,
            7,
            90,
            Convert.ToBase64String(new byte[8]));

    private sealed class StubReadRepository(QueueDefinitionModel value)
        : IQueueDefinitionReadRepository
    {
        public QueueDefinitionModel Value { get; set; } = value;
        public int FindCalls { get; private set; }
        public int ListCalls { get; private set; }

        public async Task<QueueDefinitionModel?> FindByNameAsync(
            string normalizedName,
            CancellationToken cancellationToken)
        {
            FindCalls++;
            await Task.Delay(20, cancellationToken);
            return Value;
        }

        public async Task<IReadOnlyList<QueueDefinitionModel>> ListAsync(
            CancellationToken cancellationToken)
        {
            ListCalls++;
            await Task.Delay(20, cancellationToken);
            return [Value];
        }
    }

    private sealed class StubUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult(1);

        public Task<T> ExecuteInTransactionAsync<T>(
            Func<DbConnection, DbTransaction, CancellationToken, Task<T>> action,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
