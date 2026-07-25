using NextQueue.Processing.Abstractions;

namespace NextQueue.Worker.Processing;

public sealed class QueueHandlerRegistry
{
    private readonly IReadOnlyDictionary<(string MessageType, int Version), HandlerDescriptor> _handlers;

    public QueueHandlerRegistry()
    {
        var handlers = new Dictionary<(string, int), HandlerDescriptor>();
        var assembly = typeof(QueueHandlerRegistry).Assembly;

        foreach (var implementation in assembly.GetTypes().Where(x => x is { IsAbstract: false, IsClass: true }))
        {
            foreach (var handlerInterface in implementation.GetInterfaces().Where(IsHandlerInterface))
            {
                var messageType = handlerInterface.GenericTypeArguments[0];
                var attribute = messageType.GetCustomAttributes(typeof(QueueMessageAttribute), false)
                    .Cast<QueueMessageAttribute>()
                    .SingleOrDefault()
                    ?? throw new InvalidOperationException(
                        $"{messageType.FullName} must declare QueueMessageAttribute.");
                var key = (attribute.MessageType, attribute.SchemaVersion);
                var descriptor = new HandlerDescriptor(
                    key.MessageType,
                    key.SchemaVersion,
                    messageType,
                    handlerInterface,
                    handlerInterface.GetGenericTypeDefinition() == typeof(ITransactionalQueueMessageHandler<>));

                if (!handlers.TryAdd(key, descriptor))
                    throw new InvalidOperationException(
                        $"Duplicate queue handler for {key.MessageType} v{key.SchemaVersion}.");
            }
        }

        _handlers = handlers;
    }

    public HandlerDescriptor Resolve(string messageType, int version) =>
        _handlers.TryGetValue((messageType.ToUpperInvariant(), version), out var handler)
            ? handler
            : throw new PermanentQueueException(
                "HANDLER_NOT_FOUND",
                $"No handler is registered for {messageType} v{version}.");

    private static bool IsHandlerInterface(Type type) =>
        type.IsGenericType &&
        (type.GetGenericTypeDefinition() == typeof(IQueueMessageHandler<>) ||
         type.GetGenericTypeDefinition() == typeof(ITransactionalQueueMessageHandler<>));
}

public sealed record HandlerDescriptor(
    string MessageType,
    int SchemaVersion,
    Type MessageClrType,
    Type ServiceType,
    bool IsTransactional);
