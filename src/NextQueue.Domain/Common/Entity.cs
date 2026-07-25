namespace NextQueue.Domain.Common;

public abstract class Entity<TId>
{
    public TId Id { get; protected set; } = default!;
}

public abstract class AuditableEntity<TId> : Entity<TId>
{
    public DateTime CreatedAtUtc { get; protected set; }
    public DateTime UpdatedAtUtc { get; protected set; }
    public byte[] RowVersion { get; protected set; } = [];
}
