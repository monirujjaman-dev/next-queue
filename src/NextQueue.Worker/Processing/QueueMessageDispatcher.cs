using System.Reflection;
using System.Text.Json;
using NextQueue.Application.Abstractions;
using NextQueue.Domain.Queues;
using NextQueue.Processing.Abstractions;

namespace NextQueue.Worker.Processing;

public sealed class QueueMessageDispatcher(
    IServiceProvider serviceProvider,
    QueueHandlerRegistry registry,
    IQueueOperations operations,
    IUnitOfWork unitOfWork)
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task<bool> DispatchAsync(
        ClaimedQueueItem item,
        CancellationToken cancellationToken)
    {
        var descriptor = registry.Resolve(item.MessageType, item.SchemaVersion);
        if (item.ProcessingMode == ProcessingMode.TransactionalSameDatabase != descriptor.IsTransactional)
            throw new PermanentQueueException(
                "PROCESSING_MODE_MISMATCH",
                $"Queue mode and handler mode differ for {item.MessageType} v{item.SchemaVersion}.");

        object message;
        try
        {
            message = JsonSerializer.Deserialize(
                item.Payload, descriptor.MessageClrType, SerializerOptions)
                ?? throw new JsonException("Payload deserialized to null.");
        }
        catch (JsonException exception)
        {
            throw new PermanentQueueException(
                "INVALID_MESSAGE_PAYLOAD",
                "Payload does not match the registered message contract.",
                exception);
        }

        var context = new QueueExecutionContext(
            item.ItemId, item.PublicId, item.QueueName, item.Attempt, item.CorrelationId,
            item.IdempotencyKey, item.LeaseGeneration, item.EnqueuedAtUtc, item.ClaimedAtUtc);
        var lease = new QueueLease(
            item.ItemId, item.WorkerInstanceId, item.LockToken,
            item.LeaseGeneration, item.LeaseSeconds);
        var handler = serviceProvider.GetRequiredService(descriptor.ServiceType);
        var method = descriptor.ServiceType.GetMethod(nameof(IQueueMessageHandler<object>.HandleAsync))
            ?? throw new InvalidOperationException("Queue handler method was not found.");

        if (descriptor.IsTransactional)
        {
            return await unitOfWork.ExecuteInTransactionAsync(
                async (connection, transaction, token) =>
                {
                    await InvokeAsync(
                        handler,
                        method,
                        [message, context, connection, transaction, token]);
                    return await operations.CompleteAsync(
                        lease, connection, transaction, token);
                },
                cancellationToken);
        }

        await InvokeAsync(handler, method, [message, context, cancellationToken]);
        return await operations.CompleteAsync(lease, cancellationToken);
    }

    private static async Task InvokeAsync(object handler, MethodInfo method, object?[] arguments)
    {
        try
        {
            if (method.Invoke(handler, arguments) is Task task)
                await task;
            else
                throw new InvalidOperationException("Queue handlers must return Task.");
        }
        catch (TargetInvocationException exception) when (exception.InnerException is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo
                .Capture(exception.InnerException)
                .Throw();
        }
    }
}
