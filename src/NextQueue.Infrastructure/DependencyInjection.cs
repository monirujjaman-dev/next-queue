using Dapper;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NextQueue.Application.Abstractions;
using NextQueue.Infrastructure.Auditing;
using NextQueue.Infrastructure.Caching;
using NextQueue.Infrastructure.Identity;
using NextQueue.Infrastructure.Persistence;
using NextQueue.Infrastructure.Security;
using NextQueue.Infrastructure.Time;

namespace NextQueue.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("NextQueue")
            ?? throw new InvalidOperationException("ConnectionStrings:NextQueue is required.");

        DefaultTypeMap.MatchNamesWithUnderscores = true;
        services.AddSingleton(new SqlConnectionFactory(connectionString));
        var hybridCacheSection = configuration.GetSection(
            HybridRepositoryCacheOptions.SectionName);
        services.AddOptions<HybridRepositoryCacheOptions>()
            .Bind(hybridCacheSection)
            .Validate(
                options => options.ExpirationSeconds > 0,
                "Caching:Hybrid:ExpirationSeconds must be greater than zero.")
            .Validate(
                options => options.LocalExpirationSeconds > 0 &&
                    options.LocalExpirationSeconds <= options.ExpirationSeconds,
                "Caching:Hybrid:LocalExpirationSeconds must be positive and no greater than ExpirationSeconds.")
            .Validate(
                options => options.MaximumPayloadBytes is >= 1_024 and <= 16_777_216,
                "Caching:Hybrid:MaximumPayloadBytes must be between 1 KB and 16 MB.")
            .Validate(
                options => options.MaximumKeyLength is >= 64 and <= 2_048,
                "Caching:Hybrid:MaximumKeyLength must be between 64 and 2048.")
            .ValidateOnStart();
        services.AddHybridCache(options =>
        {
            options.MaximumPayloadBytes = hybridCacheSection.GetValue(
                nameof(HybridRepositoryCacheOptions.MaximumPayloadBytes),
                1_048_576);
            options.MaximumKeyLength = hybridCacheSection.GetValue(
                nameof(HybridRepositoryCacheOptions.MaximumKeyLength),
                512);
            options.DefaultEntryOptions = new HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromSeconds(hybridCacheSection.GetValue(
                    nameof(HybridRepositoryCacheOptions.ExpirationSeconds),
                    300)),
                LocalCacheExpiration = TimeSpan.FromSeconds(hybridCacheSection.GetValue(
                    nameof(HybridRepositoryCacheOptions.LocalExpirationSeconds),
                    30))
            };
        });
        services.AddScoped<ICurrentActor, SystemCurrentActor>();
        services.AddScoped<AuditSaveChangesInterceptor>();
        services.AddDbContext<NextQueueDbContext>((provider, options) =>
            options.UseSqlServer(
                    connectionString,
                    sql => sql.MigrationsAssembly(typeof(NextQueueDbContext).Assembly.FullName)
                        .EnableRetryOnFailure(5))
                .AddInterceptors(provider.GetRequiredService<AuditSaveChangesInterceptor>()));

        services.AddIdentity<ApplicationUser, ApplicationRole>(options =>
            {
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.User.RequireUniqueEmail = true;
                options.SignIn.RequireConfirmedEmail = true;
            })
            .AddEntityFrameworkStores<NextQueueDbContext>()
            .AddDefaultTokenProviders();

        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "__Host-NextQueue";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = Microsoft.AspNetCore.Http.SameSiteMode.Strict;
            options.Cookie.SecurePolicy = Microsoft.AspNetCore.Http.CookieSecurePolicy.Always;
            options.SlidingExpiration = true;
            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.LoginPath = "/login";
            options.Events.OnRedirectToLogin = context =>
            {
                if (context.Request.Path.StartsWithSegments("/api") ||
                    context.Request.Path.StartsWithSegments("/hubs"))
                {
                    context.Response.StatusCode = Microsoft.AspNetCore.Http.StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                }
                context.Response.Redirect(context.RedirectUri);
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                if (context.Request.Path.StartsWithSegments("/api") ||
                    context.Request.Path.StartsWithSegments("/hubs"))
                {
                    context.Response.StatusCode = Microsoft.AspNetCore.Http.StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                }
                context.Response.Redirect(context.RedirectUri);
                return Task.CompletedTask;
            };
        });

        var dataProtection = services.AddDataProtection()
            .SetApplicationName("NextQueue");
        if (configuration.GetValue("DataProtection:PersistKeysToDatabase", true))
            dataProtection.PersistKeysToDbContext<NextQueueDbContext>();

        services.AddScoped<IQueueDefinitionRepository, QueueDefinitionRepository>();
        services.AddScoped<IQueueDefinitionReadRepository, QueueDefinitionReadRepository>();
        services.Decorate<
            IQueueDefinitionReadRepository,
            CachedQueueDefinitionReadRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.Decorate<IUnitOfWork, CacheInvalidatingUnitOfWork>();
        services.AddScoped<IQueueOperations, DapperQueueOperations>();
        services.AddScoped<IQueueReadService, DapperQueueReadService>();
        services.AddScoped<IApiClientService, ApiClientService>();
        services.AddSingleton<SystemTimeZone>();
        return services;
    }
}
