using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.Primitives;

namespace NextQueue.Api.Infrastructure;

internal sealed class OutputCacheSettings
{
    public const string SectionName = "Caching:Output";

    public int DashboardSeconds { get; set; } = 2;
    public int QueueDefinitionsSeconds { get; set; } = 30;
    public int OperationalSeconds { get; set; } = 3;
    public int ReferenceSeconds { get; set; } = 300;
    public long SizeLimitBytes { get; set; } = 67_108_864;
    public long MaximumBodySizeBytes { get; set; } = 1_048_576;
}

internal static class OutputCachePolicyNames
{
    public const string Dashboard = "AUTHENTICATED_DASHBOARD";
    public const string QueueDefinitions = "AUTHENTICATED_QUEUE_DEFINITIONS";
    public const string Operational = "AUTHENTICATED_OPERATIONAL";
    public const string Reference = "AUTHENTICATED_REFERENCE";
}

internal static class OutputCacheTags
{
    public const string Dashboard = "next-queue:output:dashboard";
    public const string QueueDefinitions = "next-queue:output:queue-definitions";
}

internal sealed class AuthenticatedOutputCachePolicy : IOutputCachePolicy
{
    public ValueTask CacheRequestAsync(
        OutputCacheContext context,
        CancellationToken cancellationToken)
    {
        var cacheable = CanCacheRequest(context.HttpContext);
        context.EnableOutputCaching = true;
        context.AllowCacheLookup = cacheable;
        context.AllowCacheStorage = cacheable;
        context.AllowLocking = cacheable;
        context.CacheVaryByRules.QueryKeys = "*";
        return ValueTask.CompletedTask;
    }

    public ValueTask ServeFromCacheAsync(
        OutputCacheContext context,
        CancellationToken cancellationToken) =>
        ValueTask.CompletedTask;

    public ValueTask ServeResponseAsync(
        OutputCacheContext context,
        CancellationToken cancellationToken)
    {
        var response = context.HttpContext.Response;
        if (response.StatusCode != StatusCodes.Status200OK ||
            !StringValues.IsNullOrEmpty(response.Headers.SetCookie))
        {
            context.AllowCacheStorage = false;
        }

        return ValueTask.CompletedTask;
    }

    internal static bool CanCacheRequest(HttpContext context) =>
        context.User.Identity?.IsAuthenticated == true &&
        (HttpMethods.IsGet(context.Request.Method) ||
         HttpMethods.IsHead(context.Request.Method));

    internal static string GetRoleCacheKey(ClaimsPrincipal principal)
    {
        var roles = principal.Claims
            .Where(claim => claim.Type == ClaimTypes.Role)
            .Select(claim => claim.Value)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
        return roles.Length == 0 ? "AUTHENTICATED" : string.Join('|', roles);
    }
}

internal sealed class QueueOutputCacheEvictionFilter(
    IOutputCacheStore outputCacheStore,
    ILogger<QueueOutputCacheEvictionFilter> logger) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        var result = await next(context);
        var statusCode = result is IStatusCodeHttpResult statusResult
            ? statusResult.StatusCode ?? StatusCodes.Status200OK
            : StatusCodes.Status200OK;
        if (statusCode < StatusCodes.Status400BadRequest)
            await EvictAsync();
        return result;
    }

    private async Task EvictAsync()
    {
        try
        {
            await outputCacheStore.EvictByTagAsync(
                OutputCacheTags.QueueDefinitions,
                CancellationToken.None);
            await outputCacheStore.EvictByTagAsync(
                OutputCacheTags.Dashboard,
                CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Could not evict queue-related output cache entries");
        }
    }
}

internal static class NextQueueOutputCaching
{
    public static IServiceCollection AddNextQueueOutputCaching(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var settings = configuration
            .GetSection(OutputCacheSettings.SectionName)
            .Get<OutputCacheSettings>() ?? new OutputCacheSettings();
        Validate(settings);

        services.AddOutputCache(options =>
        {
            options.SizeLimit = settings.SizeLimitBytes;
            options.MaximumBodySize = settings.MaximumBodySizeBytes;
            options.AddPolicy(
                OutputCachePolicyNames.Dashboard,
                builder => ConfigureAuthenticatedPolicy(
                    builder,
                    TimeSpan.FromSeconds(settings.DashboardSeconds),
                    OutputCacheTags.Dashboard),
                excludeDefaultPolicy: true);
            options.AddPolicy(
                OutputCachePolicyNames.QueueDefinitions,
                builder => ConfigureAuthenticatedPolicy(
                    builder,
                    TimeSpan.FromSeconds(settings.QueueDefinitionsSeconds),
                    OutputCacheTags.QueueDefinitions),
                excludeDefaultPolicy: true);
            options.AddPolicy(
                OutputCachePolicyNames.Operational,
                builder => ConfigureAuthenticatedPolicy(
                    builder,
                    TimeSpan.FromSeconds(settings.OperationalSeconds)),
                excludeDefaultPolicy: true);
            options.AddPolicy(
                OutputCachePolicyNames.Reference,
                builder => ConfigureAuthenticatedPolicy(
                    builder,
                    TimeSpan.FromSeconds(settings.ReferenceSeconds)),
                excludeDefaultPolicy: true);
        });
        services.AddScoped<QueueOutputCacheEvictionFilter>();
        return services;
    }

    private static void ConfigureAuthenticatedPolicy(
        OutputCachePolicyBuilder builder,
        TimeSpan expiration,
        string? tag = null)
    {
        builder
            .AddPolicy<AuthenticatedOutputCachePolicy>()
            .VaryByValue(context => new KeyValuePair<string, string>(
                "roles",
                AuthenticatedOutputCachePolicy.GetRoleCacheKey(context.User)))
            .Expire(expiration);
        if (tag is not null)
            builder.Tag(tag);
    }

    private static void Validate(OutputCacheSettings settings)
    {
        if (settings.DashboardSeconds is < 1 or > 60 ||
            settings.OperationalSeconds is < 1 or > 60 ||
            settings.QueueDefinitionsSeconds is < 1 or > 600 ||
            settings.ReferenceSeconds is < 1 or > 3_600)
        {
            throw new InvalidOperationException(
                "Caching:Output expiration values are outside their supported range.");
        }

        if (settings.SizeLimitBytes is < 1_048_576 or > 1_073_741_824 ||
            settings.MaximumBodySizeBytes is < 1_024 or > 16_777_216 ||
            settings.MaximumBodySizeBytes > settings.SizeLimitBytes)
        {
            throw new InvalidOperationException(
                "Caching:Output size limits are invalid.");
        }
    }
}
