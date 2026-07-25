using System.IO.Compression;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.ResponseCompression;
using NextQueue.Api.Endpoints;
using NextQueue.Api.Infrastructure;
using NextQueue.Application;
using NextQueue.Application.Abstractions;
using NextQueue.Infrastructure;
using NextQueue.Infrastructure.Persistence;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, services, logger) => logger
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "NextQueue.Api")
    .WriteTo.Console()
    .WriteTo.File(
        new Serilog.Formatting.Json.JsonFormatter(),
        "logs/nextqueue-api-.json",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 14));

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentActor, HttpCurrentActor>();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddNextQueueOutputCaching(builder.Configuration);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddSignalR();
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
    options.MimeTypes =
    [
        "application/javascript",
        "image/svg+xml",
        "text/css",
        "text/javascript"
    ];
});
builder.Services.Configure<BrotliCompressionProviderOptions>(options =>
    options.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(options =>
    options.Level = CompressionLevel.Fastest);
builder.Services.AddAntiforgery(options =>
{
    options.Cookie.Name = "__Host-NextQueue-XSRF";
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.HeaderName = "X-XSRF-TOKEN";
});
builder.Services.Configure<JsonOptions>(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    options.SerializerOptions.Converters.Add(
        new System.Text.Json.Serialization.JsonStringEnumConverter(
            new UpperSnakeCaseJsonNamingPolicy(),
            allowIntegerValues: false));
    options.SerializerOptions.Converters.Add(new UtcDateTimeJsonConverter());
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
    
    options.AddPolicy("enqueue", context => RateLimitPartition.GetTokenBucketLimiter(
        context.Request.Headers["X-API-Key"].ToString().Split('_').ElementAtOrDefault(1)
        ?? context.User.Identity?.Name
        ?? "anonymous",
        _ => new TokenBucketRateLimiterOptions
        {
            TokenLimit = 2_000,
            TokensPerPeriod = 1_000,
            ReplenishmentPeriod = TimeSpan.FromSeconds(1),
            AutoReplenishment = true,
            QueueLimit = 500
        }));
});

builder.Services.AddHealthChecks().AddCheck<SqlServerHealthCheck>("sql-server");
builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation(options =>
            options.Filter = context => !context.Request.Path.StartsWithSegments("/health"))
        .AddSqlClientInstrumentation())
    .WithMetrics(metrics => metrics
        .AddAspNetCoreInstrumentation()
        .AddRuntimeInstrumentation());
if (builder.Configuration.GetValue("OperationsBroadcast:Enabled", true))
    builder.Services.AddHostedService<OperationsBroadcastService>();

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 5 * 1024 * 1024; // 5 MB
    options.Limits.MaxRequestHeadersTotalSize = 32 * 1024;
    options.Limits.MaxRequestLineSize = 8 * 1024;
    options.Limits.MaxConcurrentConnections = 500;
    options.Limits.MaxConcurrentUpgradedConnections = 100;
    options.Limits.KeepAliveTimeout = TimeSpan.FromSeconds(30);
    options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(10);
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseSerilogRequestLogging(options =>
{
    options.MessageTemplate =
        "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms";
});
app.Use(async (context, next) =>
{
    context.Response.Headers.ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data:; connect-src 'self' ws: wss:; frame-ancestors 'none'";
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers.XFrameOptions = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    await next();
});
app.UseHttpsRedirection();
app.UseResponseCompression();
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = context =>
    {
        context.Context.Response.Headers.CacheControl =
            context.Context.Request.Path.StartsWithSegments("/assets")
                ? "public,max-age=31536000,immutable"
                : "no-cache";
    }
});
app.UseRateLimiter();
app.UseAuthentication();
app.Use(async (context, next) =>
{
    var isProtectedSurface =
        context.Request.Path.StartsWithSegments("/api") ||
        context.Request.Path.StartsWithSegments("/hubs");
    var isPasswordBootstrapPath =
        context.Request.Path.StartsWithSegments("/api/v1/auth/antiforgery") ||
        context.Request.Path.StartsWithSegments("/api/v1/auth/login") ||
        context.Request.Path.StartsWithSegments("/api/v1/auth/logout") ||
        context.Request.Path.StartsWithSegments("/api/v1/auth/me") ||
        context.Request.Path.StartsWithSegments("/api/v1/auth/change-password");

    if (isProtectedSurface &&
        !isPasswordBootstrapPath &&
        context.User.Identity?.IsAuthenticated == true)
    {
        var userManager = context.RequestServices.GetRequiredService<
            Microsoft.AspNetCore.Identity.UserManager<
                NextQueue.Infrastructure.Identity.ApplicationUser>>();
        var user = await userManager.GetUserAsync(context.User);
        if (user?.MustChangePassword == true)
        {
            context.Response.StatusCode = StatusCodes.Status428PreconditionRequired;
            await context.Response.WriteAsJsonAsync(new
            {
                type = "https://httpstatuses.com/428",
                title = "Password change required",
                status = StatusCodes.Status428PreconditionRequired,
                detail = "Replace the temporary password before using Next Queue."
            });
            return;
        }
    }
    await next();
});
app.UseAuthorization();
app.UseOutputCache();
app.UseAntiforgery();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = _ => false
}).AllowAnonymous();
app.MapHealthChecks("/health/ready").AllowAnonymous();
app.MapHub<OperationsHub>("/hubs/operations").RequireAuthorization();
app.MapNextQueueEndpoints();
app.MapFallbackToFile("index.html", new StaticFileOptions
{
    OnPrepareResponse = context =>
        context.Context.Response.Headers.CacheControl = "no-cache"
});

if (builder.Configuration.GetValue("Database:InitializeIdentityOnStartup", true))
{
    var applyMigrations = builder.Configuration.GetValue(
        "Database:ApplyMigrationsOnStartup",
        app.Environment.IsDevelopment());
    await app.Services.InitializeDatabaseAsync(builder.Configuration, applyMigrations);
}

await app.RunAsync();

public partial class Program;
