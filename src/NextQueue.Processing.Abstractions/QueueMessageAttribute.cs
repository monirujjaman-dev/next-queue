namespace NextQueue.Processing.Abstractions;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class QueueMessageAttribute(string messageType, int schemaVersion = 1) : Attribute
{
    public string MessageType { get; } = messageType.Trim().ToUpperInvariant();
    public int SchemaVersion { get; } = schemaVersion;
}
