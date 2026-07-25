using Microsoft.AspNetCore.SignalR;
using NextQueue.Application.Abstractions;

namespace NextQueue.Api.Infrastructure;

internal sealed class OperationsHub : Hub;

internal sealed class OperationsBroadcastService(
    IServiceScopeFactory scopeFactory,
    IHubContext<OperationsHub> hubContext,
    ILogger<OperationsBroadcastService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var readService = scope.ServiceProvider.GetRequiredService<IQueueReadService>();
                var summary = await readService.GetDashboardAsync(stoppingToken);
                await hubContext.Clients.All.SendAsync(
                    "operations-summary", summary, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogDebug(exception, "Operations broadcast skipped");
            }
        }
    }
}
