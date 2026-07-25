using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace NextQueue.Api.Tests;

public sealed class SecurityBoundaryTests : IClassFixture<NextQueueApiFactory>
{
    private readonly HttpClient _client;

    public SecurityBoundaryTests(NextQueueApiFactory factory)
    {
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    [Fact]
    public async Task Liveness_IsAnonymous()
    {
        var response = await _client.GetAsync("/health/live");
        Assert.True(response.IsSuccessStatusCode);
    }

    [Fact]
    public async Task CurrentUser_Returns401InsteadOfRedirect()
    {
        var response = await _client.GetAsync("/api/v1/auth/me");
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task SecurityHeaders_ArePresent()
    {
        var response = await _client.GetAsync("/health/live");
        Assert.True(response.Headers.Contains("Content-Security-Policy"));
        Assert.True(response.Headers.Contains("X-Content-Type-Options"));
        Assert.True(response.Headers.Contains("Permissions-Policy"));
    }

    [Fact]
    public async Task QueueItemEdit_RejectsAnonymousCallers()
    {
        var response = await _client.PutAsJsonAsync(
            $"/api/v1/items/{Guid.NewGuid()}",
            new
            {
                payload = new { message = "not authorized" },
                correlationId = "anonymous",
                priority = 50,
                availableAtUtc = DateTime.UtcNow
            });

        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, response.StatusCode);
    }
}

public sealed class NextQueueApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:NextQueue"] =
                    "Server=localhost,1;Database=NextQueueTests;User Id=sa;Password=NotUsed_123!;TrustServerCertificate=True;Connect Timeout=1;",
                ["Database:ApplyMigrationsOnStartup"] = "false",
                ["Database:InitializeIdentityOnStartup"] = "false",
                ["OperationsBroadcast:Enabled"] = "false",
                ["DataProtection:PersistKeysToDatabase"] = "false"
            });
        });
        builder.ConfigureTestServices(services =>
            services.AddDataProtection().UseEphemeralDataProtectionProvider());
    }
}
