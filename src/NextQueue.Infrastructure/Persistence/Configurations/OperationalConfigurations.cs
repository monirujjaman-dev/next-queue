using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextQueue.Domain.Auditing;
using NextQueue.Domain.Operations;

namespace NextQueue.Infrastructure.Persistence.Configurations;

internal sealed class WorkerInstanceConfiguration : IEntityTypeConfiguration<WorkerInstance>
{
    public void Configure(EntityTypeBuilder<WorkerInstance> builder)
    {
        builder.ToTable("WORKER_INSTANCE", "NQ");
        builder.HasKey(x => x.Id).HasName("PK_WORKER_INSTANCE");
        builder.Property(x => x.Id).HasColumnName("ID").ValueGeneratedNever();
        builder.Property(x => x.Name).HasColumnName("NAME").HasMaxLength(200).IsUnicode(false).IsRequired();
        builder.Property(x => x.MachineName).HasColumnName("MACHINE_NAME").HasMaxLength(200).IsUnicode(false).IsRequired();
        builder.Property(x => x.Version).HasColumnName("VERSION").HasMaxLength(50).IsUnicode(false).IsRequired();
        builder.Property(x => x.MaxConcurrency).HasColumnName("MAX_CONCURRENCY").IsRequired();
        builder.Property(x => x.ActiveCount).HasColumnName("ACTIVE_COUNT").IsRequired();
        builder.Property(x => x.StartedAtUtc).HasColumnName("STARTED_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.DateTime).IsRequired();
        builder.Property(x => x.LastHeartbeatAtUtc).HasColumnName("LAST_HEARTBEAT_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.DateTime).IsRequired();
        builder.Property(x => x.StoppedAtUtc).HasColumnName("STOPPED_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.NullableDateTime);
        builder.HasIndex(x => x.LastHeartbeatAtUtc).HasDatabaseName("IX_WORKER_INSTANCE_HEARTBEAT");
    }
}

internal sealed class QueueMetricConfiguration : IEntityTypeConfiguration<QueueMetric>
{
    public void Configure(EntityTypeBuilder<QueueMetric> builder)
    {
        builder.ToTable("QUEUE_METRIC_MINUTE", "NQ");
        builder.HasKey(x => x.Id).HasName("PK_QUEUE_METRIC_MINUTE");
        builder.Property(x => x.Id).HasColumnName("ID").ValueGeneratedOnAdd();
        builder.Property(x => x.QueueDefinitionId).HasColumnName("QUEUE_DEFINITION_ID").IsRequired();
        builder.Property(x => x.BucketStartUtc).HasColumnName("BUCKET_START_UTC").HasColumnType("datetime2(0)").HasConversion(UtcValueConverters.DateTime).IsRequired();
        builder.Property(x => x.EnqueuedCount).HasColumnName("ENQUEUED_COUNT").IsRequired();
        builder.Property(x => x.SucceededCount).HasColumnName("SUCCEEDED_COUNT").IsRequired();
        builder.Property(x => x.FailedCount).HasColumnName("FAILED_COUNT").IsRequired();
        builder.Property(x => x.DeadLetteredCount).HasColumnName("DEAD_LETTERED_COUNT").IsRequired();
        builder.Property(x => x.TotalDurationMilliseconds).HasColumnName("TOTAL_DURATION_MILLISECONDS").IsRequired();
        builder.HasIndex(x => new { x.QueueDefinitionId, x.BucketStartUtc }).IsUnique().HasDatabaseName("UX_QUEUE_METRIC_MINUTE_BUCKET");
    }
}

internal sealed class ApiClientConfiguration : IEntityTypeConfiguration<ApiClient>
{
    public void Configure(EntityTypeBuilder<ApiClient> builder)
    {
        builder.ToTable("API_CLIENT", "AUTH");
        builder.HasKey(x => x.Id).HasName("PK_API_CLIENT");
        builder.Property(x => x.Id).HasColumnName("ID").ValueGeneratedNever();
        builder.Property(x => x.Name).HasColumnName("NAME").HasMaxLength(150).IsUnicode().IsRequired();
        builder.Property(x => x.KeyPrefix).HasColumnName("KEY_PREFIX").HasMaxLength(24).IsUnicode(false).IsRequired();
        builder.Property(x => x.SecretHash).HasColumnName("SECRET_HASH").HasMaxLength(32).IsFixedLength().IsRequired();
        builder.Property(x => x.IsEnabled).HasColumnName("IS_ENABLED").IsRequired();
        builder.Property(x => x.ExpiresAtUtc).HasColumnName("EXPIRES_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.NullableDateTime);
        builder.Property(x => x.LastUsedAtUtc).HasColumnName("LAST_USED_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.NullableDateTime);
        builder.Property(x => x.CreatedAtUtc).HasColumnName("CREATED_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.DateTime).IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("UPDATED_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.DateTime).IsRequired();
        builder.Property(x => x.RowVersion).HasColumnName("ROW_VERSION").IsRowVersion().IsConcurrencyToken();
        builder.HasIndex(x => x.KeyPrefix).IsUnique().HasDatabaseName("UX_API_CLIENT_KEY_PREFIX");
        builder.HasMany(x => x.QueueScopes).WithOne(x => x.ApiClient).HasForeignKey(x => x.ApiClientId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_API_CLIENT_QUEUE_SCOPE_CLIENT");
    }
}

internal sealed class ApiClientQueueScopeConfiguration : IEntityTypeConfiguration<ApiClientQueueScope>
{
    public void Configure(EntityTypeBuilder<ApiClientQueueScope> builder)
    {
        builder.ToTable("API_CLIENT_QUEUE_SCOPE", "AUTH");
        builder.HasKey(x => x.Id).HasName("PK_API_CLIENT_QUEUE_SCOPE");
        builder.Property(x => x.Id).HasColumnName("ID").ValueGeneratedOnAdd();
        builder.Property(x => x.ApiClientId).HasColumnName("API_CLIENT_ID").IsRequired();
        builder.Property(x => x.QueueDefinitionId).HasColumnName("QUEUE_DEFINITION_ID").IsRequired();
        builder.Property(x => x.CanEnqueue).HasColumnName("CAN_ENQUEUE").IsRequired();
        builder.Property(x => x.CanRead).HasColumnName("CAN_READ").IsRequired();
        builder.HasIndex(x => new { x.ApiClientId, x.QueueDefinitionId }).IsUnique().HasDatabaseName("UX_API_CLIENT_QUEUE_SCOPE");
    }
}

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AUDIT_LOG", "AUDIT");
        builder.HasKey(x => x.Id).HasName("PK_AUDIT_LOG");
        builder.Property(x => x.Id).HasColumnName("ID").ValueGeneratedOnAdd();
        builder.Property(x => x.UserId).HasColumnName("USER_ID");
        builder.Property(x => x.ActorName).HasColumnName("ACTOR_NAME").HasMaxLength(256).IsUnicode().IsRequired();
        builder.Property(x => x.Action).HasColumnName("ACTION").HasMaxLength(100).IsUnicode(false).IsRequired();
        builder.Property(x => x.EntityType).HasColumnName("ENTITY_TYPE").HasMaxLength(200).IsUnicode(false).IsRequired();
        builder.Property(x => x.EntityId).HasColumnName("ENTITY_ID").HasMaxLength(100).IsUnicode(false);
        builder.Property(x => x.BeforeJson).HasColumnName("BEFORE_JSON").HasColumnType("nvarchar(max)");
        builder.Property(x => x.AfterJson).HasColumnName("AFTER_JSON").HasColumnType("nvarchar(max)");
        builder.Property(x => x.CorrelationId).HasColumnName("CORRELATION_ID").HasMaxLength(100).IsUnicode(false);
        builder.Property(x => x.TraceId).HasColumnName("TRACE_ID").HasMaxLength(64).IsUnicode(false);
        builder.Property(x => x.IpAddress).HasColumnName("IP_ADDRESS").HasMaxLength(64).IsUnicode(false);
        builder.Property(x => x.OccurredAtUtc).HasColumnName("OCCURRED_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.DateTime).IsRequired();
        builder.HasIndex(x => x.OccurredAtUtc).HasDatabaseName("IX_AUDIT_LOG_OCCURRED");
        builder.HasIndex(x => new { x.EntityType, x.EntityId }).HasDatabaseName("IX_AUDIT_LOG_ENTITY");
    }
}

internal sealed class UserEventLogConfiguration : IEntityTypeConfiguration<UserEventLog>
{
    public void Configure(EntityTypeBuilder<UserEventLog> builder)
    {
        builder.ToTable("USER_EVENT_LOG", "AUDIT");
        builder.HasKey(x => x.Id).HasName("PK_USER_EVENT_LOG");
        builder.Property(x => x.Id).HasColumnName("ID").ValueGeneratedOnAdd();
        builder.Property(x => x.UserId).HasColumnName("USER_ID");
        builder.Property(x => x.EventType).HasColumnName("EVENT_TYPE").HasMaxLength(100).IsUnicode(false).IsRequired();
        builder.Property(x => x.IsSuccessful).HasColumnName("IS_SUCCESSFUL").IsRequired();
        builder.Property(x => x.Detail).HasColumnName("DETAIL").HasMaxLength(2_000).IsUnicode();
        builder.Property(x => x.CorrelationId).HasColumnName("CORRELATION_ID").HasMaxLength(100).IsUnicode(false);
        builder.Property(x => x.IpAddress).HasColumnName("IP_ADDRESS").HasMaxLength(64).IsUnicode(false);
        builder.Property(x => x.UserAgent).HasColumnName("USER_AGENT").HasMaxLength(512).IsUnicode();
        builder.Property(x => x.OccurredAtUtc).HasColumnName("OCCURRED_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.DateTime).IsRequired();
        builder.HasIndex(x => x.OccurredAtUtc).HasDatabaseName("IX_USER_EVENT_LOG_OCCURRED");
        builder.HasIndex(x => new { x.UserId, x.OccurredAtUtc }).HasDatabaseName("IX_USER_EVENT_LOG_USER_OCCURRED");
    }
}
