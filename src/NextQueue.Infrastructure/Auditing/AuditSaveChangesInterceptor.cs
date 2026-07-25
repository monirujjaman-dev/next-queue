using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NextQueue.Application.Abstractions;
using NextQueue.Domain.Auditing;
using NextQueue.Domain.Operations;
using NextQueue.Domain.Queues;
using NextQueue.Infrastructure.Identity;

namespace NextQueue.Infrastructure.Auditing;

internal sealed class AuditSaveChangesInterceptor(ICurrentActor actor) : SaveChangesInterceptor
{
    private static readonly HashSet<string> SensitiveProperties =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "PasswordHash", "SecurityStamp", "ConcurrencyStamp", "SecretHash",
            "Payload", "BeforeJson", "AfterJson"
        };

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        var context = eventData.Context;
        if (context is null) return base.SavingChangesAsync(eventData, result, cancellationToken);

        var auditLogs = context.ChangeTracker.Entries()
            .Where(ShouldAudit)
            .Select(CreateAuditLog)
            .ToList();
        if (auditLogs.Count > 0)
            context.Set<AuditLog>().AddRange(auditLogs);

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static bool ShouldAudit(EntityEntry entry) =>
        entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted &&
        entry.Entity is QueueDefinition or ApiClient or ApiClientQueueScope
            or ApplicationUser or ApplicationRole;

    private AuditLog CreateAuditLog(EntityEntry entry)
    {
        var before = entry.State == EntityState.Added ? null : Serialize(entry.Properties, original: true);
        var after = entry.State == EntityState.Deleted ? null : Serialize(entry.Properties, original: false);
        var primaryKey = entry.Metadata.FindPrimaryKey()?.Properties
            .Select(property => entry.Property(property.Name).CurrentValue?.ToString())
            .FirstOrDefault();

        return AuditLog.Create(
            actor.UserId,
            actor.Name,
            entry.State.ToString().ToUpperInvariant(),
            entry.Metadata.ClrType.Name,
            primaryKey,
            before,
            after,
            actor.CorrelationId,
            actor.TraceId,
            actor.IpAddress,
            DateTime.UtcNow);
    }

    private static string Serialize(IEnumerable<PropertyEntry> properties, bool original)
    {
        var values = properties.ToDictionary(
            property => property.Metadata.Name,
            property => SensitiveProperties.Contains(property.Metadata.Name)
                ? "[REDACTED]"
                : original ? property.OriginalValue : property.CurrentValue);
        return JsonSerializer.Serialize(values);
    }
}

internal sealed class SystemCurrentActor : ICurrentActor
{
    public Guid? UserId => null;
    public string Name => "SYSTEM";
    public string? CorrelationId => null;
    public string? TraceId => System.Diagnostics.Activity.Current?.TraceId.ToString();
    public string? IpAddress => null;
}
