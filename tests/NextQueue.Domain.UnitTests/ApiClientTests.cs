using System.Security.Cryptography;
using NextQueue.Domain.Operations;

namespace NextQueue.Domain.UnitTests;

public sealed class ApiClientTests
{
    [Fact]
    public void ReplaceQueueScopes_AddsAndRemovesOnlyRequestedQueues()
    {
        var clientId = Guid.NewGuid();
        var client = ApiClient.Create(
            clientId,
            "Order producer",
            "prefix",
            SHA256.HashData("secret"u8),
            null,
            DateTime.UtcNow);
        client.QueueScopes.Add(ApiClientQueueScope.Create(clientId, 1, true, true));
        client.QueueScopes.Add(ApiClientQueueScope.Create(clientId, 2, true, true));

        client.ReplaceQueueScopes([2, 3], DateTime.UtcNow.AddMinutes(1));

        Assert.Equal(
            [2, 3],
            client.QueueScopes
                .Select(scope => scope.QueueDefinitionId)
                .Order()
                .ToArray());
    }

    [Fact]
    public void ReplaceQueueScopes_RejectsEmptyPermissions()
    {
        var client = ApiClient.Create(
            Guid.NewGuid(),
            "Order producer",
            "prefix",
            SHA256.HashData("secret"u8),
            null,
            DateTime.UtcNow);

        Assert.Throws<ArgumentException>(() =>
            client.ReplaceQueueScopes([], DateTime.UtcNow));
    }
}
