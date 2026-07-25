using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using NextQueue.Application.Abstractions;
using NextQueue.Domain.Operations;
using NextQueue.Domain.Queues;
using NextQueue.Infrastructure.Persistence;

namespace NextQueue.Infrastructure.Security;

internal sealed class ApiClientService(NextQueueDbContext dbContext) : IApiClientService
{
    public async Task<IReadOnlyList<ApiClientSummary>> ListAsync(
        CancellationToken cancellationToken)
    {
        var clients = await dbContext.ApiClients
            .AsNoTracking()
            .Include(x => x.QueueScopes)
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);
        var queueNames = await dbContext.QueueDefinitions
            .AsNoTracking()
            .ToDictionaryAsync(x => x.Id, x => x.Name, cancellationToken);
        return clients.Select(client => new ApiClientSummary(
            client.Id,
            client.Name,
            client.KeyPrefix,
            client.IsEnabled,
            client.ExpiresAtUtc,
            client.LastUsedAtUtc,
            client.CreatedAtUtc,
            client.QueueScopes
                .Select(scope => queueNames.GetValueOrDefault(
                    scope.QueueDefinitionId,
                    $"QUEUE:{scope.QueueDefinitionId}"))
                .OrderBy(name => name)
                .ToArray(),
            Convert.ToBase64String(client.RowVersion))).ToArray();
    }

    public async Task<ApiClientCredential> CreateAsync(
        string name,
        IReadOnlyCollection<string> queueNames,
        DateTime? expiresAtUtc,
        CancellationToken cancellationToken)
    {
        Validate(name, queueNames, expiresAtUtc);
        var normalizedQueues = queueNames.Select(QueueDefinition.NormalizeName).Distinct().ToArray();
        var queues = await dbContext.QueueDefinitions
            .Where(x => normalizedQueues.Contains(x.Name))
            .ToListAsync(cancellationToken);
        if (queues.Count != normalizedQueues.Length)
            throw new InvalidOperationException("One or more queue names do not exist.");

        var (client, apiKey) = CreateClient(name, expiresAtUtc);
        foreach (var queue in queues)
            client.QueueScopes.Add(ApiClientQueueScope.Create(client.Id, queue.Id, true, true));

        dbContext.ApiClients.Add(client);
        await dbContext.SaveChangesAsync(cancellationToken);
        return new ApiClientCredential(client.Id, client.Name, apiKey, expiresAtUtc);
    }

    public async Task<ApiClientCredential?> RotateAsync(
        Guid clientId,
        DateTime? expiresAtUtc,
        CancellationToken cancellationToken)
    {
        var existing = await dbContext.ApiClients
            .Include(x => x.QueueScopes)
            .SingleOrDefaultAsync(x => x.Id == clientId, cancellationToken);
        if (existing is null) return null;
        if (expiresAtUtc.HasValue &&
            (expiresAtUtc.Value.Kind != DateTimeKind.Utc ||
             expiresAtUtc.Value <= DateTime.UtcNow))
            throw new ArgumentException("API client expiry must be a future UTC timestamp.");

        var effectiveExpiry = expiresAtUtc ?? existing.ExpiresAtUtc;
        var (replacement, apiKey) = CreateClient(existing.Name, effectiveExpiry);
        foreach (var scope in existing.QueueScopes)
            replacement.QueueScopes.Add(ApiClientQueueScope.Create(
                replacement.Id,
                scope.QueueDefinitionId,
                scope.CanEnqueue,
                scope.CanRead));

        existing.Disable(DateTime.UtcNow);
        dbContext.ApiClients.Add(replacement);
        await dbContext.SaveChangesAsync(cancellationToken);
        return new ApiClientCredential(
            replacement.Id,
            replacement.Name,
            apiKey,
            replacement.ExpiresAtUtc);
    }

    public async Task<ApiClientSummary?> UpdateQueueScopesAsync(
        Guid clientId,
        IReadOnlyCollection<string> queueNames,
        string expectedRowVersion,
        CancellationToken cancellationToken)
    {
        ValidateQueueNames(queueNames);
        var rowVersion = ParseRowVersion(expectedRowVersion);
        var normalizedQueueNames = queueNames
            .Select(QueueDefinition.NormalizeName)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var queues = await dbContext.QueueDefinitions
            .AsNoTracking()
            .Where(queue => normalizedQueueNames.Contains(queue.Name))
            .ToListAsync(cancellationToken);
        if (queues.Count != normalizedQueueNames.Length)
            throw new InvalidOperationException("One or more queue names do not exist.");

        var client = await dbContext.ApiClients
            .Include(x => x.QueueScopes)
            .SingleOrDefaultAsync(x => x.Id == clientId, cancellationToken);
        if (client is null) return null;

        dbContext.Entry(client)
            .Property(x => x.RowVersion)
            .OriginalValue = rowVersion;
        client.ReplaceQueueScopes(
            queues.Select(queue => queue.Id),
            DateTime.UtcNow);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException(
                "The API client permissions changed after they were loaded. Refresh and try again.");
        }

        return new ApiClientSummary(
            client.Id,
            client.Name,
            client.KeyPrefix,
            client.IsEnabled,
            client.ExpiresAtUtc,
            client.LastUsedAtUtc,
            client.CreatedAtUtc,
            normalizedQueueNames.OrderBy(name => name).ToArray(),
            Convert.ToBase64String(client.RowVersion));
    }

    public async Task<bool> DisableAsync(
        Guid clientId,
        CancellationToken cancellationToken)
    {
        var client = await dbContext.ApiClients.SingleOrDefaultAsync(
            x => x.Id == clientId,
            cancellationToken);
        if (client is null) return false;
        client.Disable(DateTime.UtcNow);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<ApiClientPrincipal?> AuthenticateAsync(
        string apiKey,
        string queueName,
        bool requiresEnqueue,
        CancellationToken cancellationToken)
    {
        var segments = apiKey.Split('_', 3);
        if (segments is not ["nq", _, _]) return null;

        var prefix = segments[1];
        var normalizedQueue = QueueDefinition.NormalizeName(queueName);
        var client = await dbContext.ApiClients
            .AsNoTracking()
            .Include(x => x.QueueScopes)
            .SingleOrDefaultAsync(x => x.KeyPrefix == prefix, cancellationToken);

        if (client is null || !client.IsEnabled ||
            client.ExpiresAtUtc.HasValue && client.ExpiresAtUtc.Value <= DateTime.UtcNow)
            return null;

        var suppliedHash = SHA256.HashData(Encoding.UTF8.GetBytes(apiKey));
        if (!CryptographicOperations.FixedTimeEquals(suppliedHash, client.SecretHash))
            return null;

        var queue = await dbContext.QueueDefinitions
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.Name == normalizedQueue, cancellationToken);
        
        if (queue is null) return null;
        var scope = client.QueueScopes.SingleOrDefault(x => x.QueueDefinitionId == queue.Id);
        if (scope is null || requiresEnqueue && !scope.CanEnqueue) return null;

        client.MarkUsed(DateTime.UtcNow);
        await dbContext
            .ApiClients
            .Where(x => x.Id == client.Id)
            .ExecuteUpdateAsync(x => x.SetProperty(y => y.LastUsedAtUtc, DateTime.UtcNow), cancellationToken);

        return new ApiClientPrincipal(client.Id, client.Name);
    }

    private static (ApiClient Client, string ApiKey) CreateClient(
        string name,
        DateTime? expiresAtUtc)
    {
        var clientId = Guid.CreateVersion7();
        var prefix = Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();
        var secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace("+", "-", StringComparison.Ordinal)
            .Replace("/", "_", StringComparison.Ordinal)
            .TrimEnd('=');
        var apiKey = $"nq_{prefix}_{secret}";
        var client = ApiClient.Create(
            clientId,
            name,
            prefix,
            SHA256.HashData(Encoding.UTF8.GetBytes(apiKey)),
            expiresAtUtc,
            DateTime.UtcNow);
        return (client, apiKey);
    }

    private static void Validate(
        string name,
        IReadOnlyCollection<string> queueNames,
        DateTime? expiresAtUtc)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 150)
            throw new ArgumentException("API client name is required and cannot exceed 150 characters.");
        ValidateQueueNames(queueNames);
        if (expiresAtUtc.HasValue &&
            (expiresAtUtc.Value.Kind != DateTimeKind.Utc ||
             expiresAtUtc.Value <= DateTime.UtcNow))
            throw new ArgumentException("API client expiry must be a future UTC timestamp.");
    }

    private static void ValidateQueueNames(IReadOnlyCollection<string> queueNames)
    {
        if (queueNames is null || queueNames.Count is < 1 or > 100)
            throw new ArgumentException("Select between one and 100 queues.");
        if (queueNames.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Queue names cannot be empty.");
    }

    private static byte[] ParseRowVersion(string expectedRowVersion)
    {
        byte[] rowVersion;
        try
        {
            rowVersion = Convert.FromBase64String(expectedRowVersion);
        }
        catch (FormatException)
        {
            throw new ArgumentException(
                "If-Match must contain a valid row-version ETag.",
                nameof(expectedRowVersion));
        }

        if (rowVersion.Length != 8)
            throw new ArgumentException(
                "If-Match must contain an eight-byte SQL row-version ETag.",
                nameof(expectedRowVersion));
        return rowVersion;
    }
}
