using System.Data.Common;

namespace NextQueue.Processing.Abstractions;

public interface IQueueMessageHandler<in TMessage>
{
    Task HandleAsync(
        TMessage message,
        QueueExecutionContext context,
        CancellationToken cancellationToken);
}

public interface ITransactionalQueueMessageHandler<in TMessage>
{
    Task HandleAsync(
        TMessage message,
        QueueExecutionContext context,
        DbConnection connection,
        DbTransaction transaction,
        CancellationToken cancellationToken);
}

public sealed class PermanentQueueException(string code, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public string Code { get; } = code;
}
