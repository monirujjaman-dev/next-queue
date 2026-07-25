using Microsoft.EntityFrameworkCore;
using NextQueue.Application;
using NextQueue.Infrastructure;
using NextQueue.Worker.Processing;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Serilog;
using TickerQ.DependencyInjection;
using TickerQ.EntityFrameworkCore.DependencyInjection;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSerilog((services, logger) => logger
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "NextQueue.Worker")
    .WriteTo.Console()
    .WriteTo.File(
        new Serilog.Formatting.Json.JsonFormatter(),
        "logs/nextqueue-worker-.json",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 14));
builder.Services.AddWindowsService(options => options.ServiceName = "Next Queue Worker");
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var workerOptions = builder.Configuration.GetSection(WorkerOptions.SectionName)
    .Get<WorkerOptions>() ?? new WorkerOptions();
builder.Services.AddSingleton(workerOptions);
builder.Services.AddSingleton<QueueHandlerRegistry>();
builder.Services.Scan(scan => scan
    .FromAssemblyOf<Program>()
    .AddClasses(
        classes => classes.AssignableTo(typeof(
            NextQueue.Processing.Abstractions.IQueueMessageHandler<>)),
        publicOnly: false)
    .AsImplementedInterfaces()
    .WithScopedLifetime()
    .AddClasses(
        classes => classes.AssignableTo(typeof(
            NextQueue.Processing.Abstractions.ITransactionalQueueMessageHandler<>)),
        publicOnly: false)
    .AsImplementedInterfaces()
    .WithScopedLifetime());
builder.Services.AddScoped<QueueMessageDispatcher>();
builder.Services.AddHostedService<QueueWorkerService>();
builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing.AddSqlClientInstrumentation())
    .WithMetrics(metrics => metrics.AddRuntimeInstrumentation());

var connectionString = builder.Configuration.GetConnectionString("NextQueue")
    ?? throw new InvalidOperationException("ConnectionStrings:NextQueue is required.");
builder.Services.AddTickerQ(options =>
{
    options.ConfigureScheduler(scheduler =>
    {
        scheduler.MaxConcurrency = Math.Max(2, workerOptions.EffectiveMaxConcurrency / 2);
        scheduler.NodeIdentifier = $"{Environment.MachineName}-{workerOptions.InstanceName}";
        scheduler.SchedulerTimeZone =
            TimeZoneConverter.TZConvert.GetTimeZoneInfo("Bangladesh Standard Time");
        scheduler.MinPollingInterval = TimeSpan.FromSeconds(1);
    });
    options.AddOperationalStore(store =>
        store.UseTickerQDbContext<NextQueue.Infrastructure.Persistence.NextQueueTickerDbContext>(
            db => db.UseSqlServer(connectionString),
            schema: "TICKER"));
});

var host = builder.Build();

if (builder.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
{
    await using var scope = host.Services.CreateAsyncScope();
    var applicationDbContext = scope.ServiceProvider.GetRequiredService<
        NextQueue.Infrastructure.Persistence.NextQueueDbContext>();
    await applicationDbContext.Database.MigrateAsync();
    var tickerDbContext = scope.ServiceProvider.GetRequiredService<
        NextQueue.Infrastructure.Persistence.NextQueueTickerDbContext>();
    await tickerDbContext.Database.MigrateAsync();
}

host.UseTickerQ();
await host.RunAsync();

public partial class Program;
