using NextQueue.Processing.Abstractions;

namespace NextQueue.Worker.Handlers;

[QueueMessage("SYSTEM.PROBE", 1)]
public sealed record SystemProbeMessage(string Message, string? Source);

public sealed class SystemProbeHandler(ILogger<SystemProbeHandler> logger)
    : IQueueMessageHandler<SystemProbeMessage>
{
    public Task HandleAsync(
        SystemProbeMessage message,
        QueueExecutionContext context,
        CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Processed system probe {QueueItemId} from {Source}: {Message}",
            context.PublicId,
            message.Source,
            message.Message);
        return Task.CompletedTask;
    }
}
