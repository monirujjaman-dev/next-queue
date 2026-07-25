using System.Reflection;
using System.Threading.Channels;
using NextQueue.Application.Abstractions;
using NextQueue.Domain.Queues;
using NextQueue.Processing.Abstractions;

namespace NextQueue.Worker.Processing;

public sealed class QueueWorkerService(
    IServiceScopeFactory scopeFactory,
    WorkerOptions options,
    ILogger<QueueWorkerService> logger) : BackgroundService
{
    private readonly Guid _workerId = Guid.CreateVersion7();
    private int _inFlight;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var concurrency = Math.Max(1, options.EffectiveMaxConcurrency);
        var channel = Channel.CreateBounded<ClaimedQueueItem>(new BoundedChannelOptions(concurrency)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleWriter = true,
            SingleReader = false,
            AllowSynchronousContinuations = false
        });

        logger.LogInformation(
            "Starting worker {WorkerId} with concurrency {Concurrency}",
            _workerId, concurrency);
        using var processingStop = new CancellationTokenSource();
        var consumers = Enumerable.Range(0, concurrency)
            .Select(_ => ConsumeAsync(channel.Reader, processingStop.Token))
            .ToArray();
        var heartbeat = HeartbeatAsync(stoppingToken);

        try
        {
            await PollAsync(channel.Writer, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation(
                "Worker is draining in-flight items for up to {GraceSeconds} seconds",
                options.ShutdownGraceSeconds);
        }
        finally
        {
            channel.Writer.TryComplete();
            try
            {
                await Task.WhenAll(consumers).WaitAsync(
                    TimeSpan.FromSeconds(options.ShutdownGraceSeconds), stoppingToken);
            }
            catch (TimeoutException)
            {
                logger.LogWarning(
                    "Graceful drain timed out; remaining leases will be recovered");
                await processingStop.CancelAsync();
                try { await Task.WhenAll(consumers); }
                catch (OperationCanceledException) { }
            }
            finally
            {
                await processingStop.CancelAsync();
            }
            try { await heartbeat; }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        }
    }

    private async Task PollAsync(
        ChannelWriter<ClaimedQueueItem> writer,
        CancellationToken cancellationToken)
    {
        var pollDelay = options.MinimumPollMilliseconds;
        var queueRefreshAt = DateTime.MinValue;
        IReadOnlyList<QueueDefinition> queues = [];

        while (!cancellationToken.IsCancellationRequested)
        {
            if (DateTime.UtcNow >= queueRefreshAt)
            {
                await using var refreshScope = scopeFactory.CreateAsyncScope();
                var repository = refreshScope.ServiceProvider
                    .GetRequiredService<IQueueDefinitionRepository>();
                queues = (await repository.ListAsync(cancellationToken))
                    .Where(x => x.IsEnabled && !x.IsPaused)
                    .ToList();
                queueRefreshAt = DateTime.UtcNow.AddSeconds(options.QueueRefreshSeconds);
            }

            var claimedAny = false;
            foreach (var queue in queues)
            {
                var available = Math.Max(
                    0,
                    options.EffectiveMaxConcurrency - Volatile.Read(ref _inFlight));
                if (available == 0) break;

                await using var scope = scopeFactory.CreateAsyncScope();
                var operations = scope.ServiceProvider.GetRequiredService<IQueueOperations>();
                var claimed = await operations.ClaimBatchAsync(
                    queue.Name,
                    _workerId,
                    Math.Min(available, queue.BatchSize),
                    cancellationToken);
                foreach (var item in claimed)
                {
                    Interlocked.Increment(ref _inFlight);
                    await writer.WriteAsync(item, cancellationToken);
                    claimedAny = true;
                }
            }

            pollDelay = claimedAny
                ? options.MinimumPollMilliseconds
                : Math.Min(options.MaximumPollMilliseconds, pollDelay * 2);
            await Task.Delay(pollDelay, cancellationToken);
        }
    }

    private async Task ConsumeAsync(
        ChannelReader<ClaimedQueueItem> reader,
        CancellationToken stoppingToken)
    {
        await foreach (var item in reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await ProcessAsync(item, stoppingToken);
            }
            finally
            {
                Interlocked.Decrement(ref _inFlight);
            }
        }
    }

    private async Task ProcessAsync(
        ClaimedQueueItem item,
        CancellationToken stoppingToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var operations = scope.ServiceProvider.GetRequiredService<IQueueOperations>();
        var dispatcher = scope.ServiceProvider.GetRequiredService<QueueMessageDispatcher>();
        var lease = new QueueLease(
            item.ItemId, item.WorkerInstanceId, item.LockToken,
            item.LeaseGeneration, item.LeaseSeconds);
        using var leaseLost = new CancellationTokenSource();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            stoppingToken, leaseLost.Token);
        using var heartbeatStop = new CancellationTokenSource();
        using var heartbeatLinked = CancellationTokenSource.CreateLinkedTokenSource(
            stoppingToken, heartbeatStop.Token);
        var heartbeatTask = RenewLeaseAsync(
            operations, lease, item.HeartbeatSeconds, leaseLost, heartbeatLinked.Token);

        try
        {
            var completed = await dispatcher.DispatchAsync(item, linked.Token);
            if (!completed)
                logger.LogWarning(
                    "Completion rejected for item {QueueItemId}; ownership was lost",
                    item.PublicId);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation(
                "Worker stopping; item {QueueItemId} will recover after lease expiry",
                item.PublicId);
        }
        catch (OperationCanceledException) when (leaseLost.IsCancellationRequested)
        {
            logger.LogWarning("Lease lost while processing item {QueueItemId}", item.PublicId);
        }
        catch (Exception exception)
        {
            var actual = Unwrap(exception);
            var permanent = actual is PermanentQueueException;
            var code = actual is PermanentQueueException queueException
                ? queueException.Code
                : "HANDLER_FAILURE";
            var detail = actual.ToString();
            if (detail.Length > 8_000) detail = detail[..8_000];

            await operations.FailAsync(
                lease,
                new QueueFailure(
                    code, actual.Message[..Math.Min(actual.Message.Length, 2_000)],
                    detail, permanent, DateTime.UtcNow),
                stoppingToken);
            logger.LogError(
                actual,
                "Queue item {QueueItemId} failed with {FailureCode}",
                item.PublicId,
                code);
        }
        finally
        {
            await heartbeatStop.CancelAsync();
            try { await heartbeatTask; }
            catch (OperationCanceledException) { }
        }
    }

    private static async Task RenewLeaseAsync(
        IQueueOperations operations,
        QueueLease lease,
        int heartbeatSeconds,
        CancellationTokenSource leaseLost,
        CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(heartbeatSeconds));
        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            if (!await operations.RenewLeaseAsync(lease, cancellationToken))
            {
                await leaseLost.CancelAsync();
                return;
            }
        }
    }

    private async Task HeartbeatAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10));
        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var operations = scope.ServiceProvider.GetRequiredService<IQueueOperations>();
                await operations.HeartbeatWorkerAsync(
                    new WorkerHeartbeat(
                        _workerId,
                        options.InstanceName,
                        Environment.MachineName,
                        Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.0.0",
                        options.EffectiveMaxConcurrency,
                        Volatile.Read(ref _inFlight),
                        DateTime.UtcNow),
                    cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Worker heartbeat failed");
            }
        }
        while (await timer.WaitForNextTickAsync(cancellationToken));
    }

    private static Exception Unwrap(Exception exception) =>
        exception is TargetInvocationException { InnerException: not null } target
            ? target.InnerException!
            : exception;
}
