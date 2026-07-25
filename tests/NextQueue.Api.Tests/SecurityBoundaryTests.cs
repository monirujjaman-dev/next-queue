using System.Net.Http.Json;
using System.Text.RegularExpressions;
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

    [Theory]
    [InlineData("/api/v1/dashboard/totals")]
    [InlineData("/api/v1/dashboard/workers")]
    [InlineData("/api/v1/dashboard/queues")]
    [InlineData("/api/v1/dashboard/throughput")]
    public async Task DashboardPanels_RequireAuthentication(string path)
    {
        var response = await _client.GetAsync(path);

        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task AuditLogDetail_RequiresAuthentication()
    {
        var response = await _client.GetAsync("/api/v1/admin/audit-logs/1");

        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task ApiClientQueueScopeUpdate_RejectsAnonymousCallers()
    {
        var response = await _client.PutAsJsonAsync(
            $"/api/v1/admin/api-clients/{Guid.NewGuid()}/queue-scopes",
            new { queueNames = new[] { "ORDERS.PROCESS" } });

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

    [Fact]
    public async Task DeadLetterReplay_RejectsAnonymousCallers()
    {
        var response = await _client.PostAsync(
            $"/api/v1/items/{Guid.NewGuid()}/replay",
            content: null);

        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task ProductionAssets_AreCompressedAndImmutable()
    {
        var indexResponse = await _client.GetAsync("/");
        indexResponse.EnsureSuccessStatusCode();
        Assert.True(indexResponse.Headers.CacheControl?.NoCache);

        var index = await indexResponse.Content.ReadAsStringAsync();
        var assetPath = Regex.Match(
            index,
            "src=\"(?<path>/assets/[^\"]+\\.js)\"",
            RegexOptions.CultureInvariant).Groups["path"].Value;
        Assert.NotEmpty(assetPath);

        using var request = new HttpRequestMessage(HttpMethod.Get, assetPath);
        request.Headers.AcceptEncoding.ParseAdd("br");
        var assetResponse = await _client.SendAsync(request);

        assetResponse.EnsureSuccessStatusCode();
        Assert.True(assetResponse.Headers.CacheControl?.Public);
        Assert.Equal(TimeSpan.FromDays(365), assetResponse.Headers.CacheControl?.MaxAge);
        Assert.Contains(
            "immutable",
            assetResponse.Headers.CacheControl?.Extensions
                .Select(extension => extension.Name) ?? []);
        Assert.Contains("br", assetResponse.Content.Headers.ContentEncoding);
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
