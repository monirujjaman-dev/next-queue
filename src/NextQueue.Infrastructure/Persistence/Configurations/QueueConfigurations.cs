using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextQueue.Domain.Queues;

namespace NextQueue.Infrastructure.Persistence.Configurations;

internal sealed class QueueDefinitionConfiguration : IEntityTypeConfiguration<QueueDefinition>
{
    public void Configure(EntityTypeBuilder<QueueDefinition> builder)
    {
        builder.ToTable("QUEUE_DEFINITION", "NQ", table =>
        {
            table.HasCheckConstraint("CK_QUEUE_DEFINITION_CONCURRENCY", "[MAX_CONCURRENCY] BETWEEN 1 AND 10000");
            table.HasCheckConstraint("CK_QUEUE_DEFINITION_HEARTBEAT", "[HEARTBEAT_SECONDS] >= 5 AND [HEARTBEAT_SECONDS] * 3 <= [LEASE_SECONDS]");
            table.HasCheckConstraint("CK_QUEUE_DEFINITION_RETENTION", "[HOT_RETENTION_DAYS] >= 1 AND [ARCHIVE_RETENTION_DAYS] >= [HOT_RETENTION_DAYS]");
        });
        builder.HasKey(x => x.Id).HasName("PK_QUEUE_DEFINITION");
        builder.Property(x => x.Id).HasColumnName("ID").ValueGeneratedOnAdd();
        builder.Property(x => x.Name).HasColumnName("NAME").HasMaxLength(100).IsUnicode(false).IsRequired();
        builder.Property(x => x.DisplayName).HasColumnName("DISPLAY_NAME").HasMaxLength(150).IsUnicode().IsRequired();
        builder.Property(x => x.Description).HasColumnName("DESCRIPTION").HasMaxLength(1_000).IsUnicode();
        builder.Property(x => x.ProcessingMode).HasColumnName("PROCESSING_MODE").HasConversion<byte>().IsRequired();
        builder.Property(x => x.IsEnabled).HasColumnName("IS_ENABLED").HasDefaultValue(true).IsRequired();
        builder.Property(x => x.IsPaused).HasColumnName("IS_PAUSED").HasDefaultValue(false).IsRequired();
        builder.Property(x => x.MaxConcurrency).HasColumnName("MAX_CONCURRENCY").IsRequired();
        builder.Property(x => x.BatchSize).HasColumnName("BATCH_SIZE").IsRequired();
        builder.Property(x => x.LeaseSeconds).HasColumnName("LEASE_SECONDS").IsRequired();
        builder.Property(x => x.HeartbeatSeconds).HasColumnName("HEARTBEAT_SECONDS").IsRequired();
        builder.Property(x => x.MaxAttempts).HasColumnName("MAX_ATTEMPTS").IsRequired();
        builder.Property(x => x.BackoffStrategy).HasColumnName("BACKOFF_STRATEGY").HasConversion<byte>().IsRequired();
        builder.Property(x => x.InitialRetryDelaySeconds).HasColumnName("INITIAL_RETRY_DELAY_SECONDS").IsRequired();
        builder.Property(x => x.MaximumRetryDelaySeconds).HasColumnName("MAXIMUM_RETRY_DELAY_SECONDS").IsRequired();
        builder.Property(x => x.PayloadLimitBytes).HasColumnName("PAYLOAD_LIMIT_BYTES").HasDefaultValue(262_144).IsRequired();
        builder.Property(x => x.HotRetentionDays).HasColumnName("HOT_RETENTION_DAYS").HasDefaultValue(7).IsRequired();
        builder.Property(x => x.ArchiveRetentionDays).HasColumnName("ARCHIVE_RETENTION_DAYS").HasDefaultValue(90).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnName("CREATED_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.DateTime).HasDefaultValueSql("SYSUTCDATETIME()").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("UPDATED_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.DateTime).HasDefaultValueSql("SYSUTCDATETIME()").IsRequired();
        builder.Property(x => x.RowVersion).HasColumnName("ROW_VERSION").IsRowVersion().IsConcurrencyToken();
        builder.HasIndex(x => x.Name).IsUnique().HasDatabaseName("UX_QUEUE_DEFINITION_NAME");
    }
}

internal sealed class QueueItemConfiguration : IEntityTypeConfiguration<QueueItem>
{
    public void Configure(EntityTypeBuilder<QueueItem> builder)
    {
        builder.ToTable("QUEUE_ITEM", "NQ", table =>
        {
            table.HasCheckConstraint("CK_QUEUE_ITEM_PAYLOAD_JSON", "ISJSON([PAYLOAD]) = 1");
            table.HasCheckConstraint("CK_QUEUE_ITEM_PRIORITY", "[PRIORITY] BETWEEN 0 AND 100");
            table.HasCheckConstraint("CK_QUEUE_ITEM_STATUS", "[STATUS] BETWEEN 1 AND 5");
        });
        builder.HasKey(x => x.Id).HasName("PK_QUEUE_ITEM");
        builder.Property(x => x.Id).HasColumnName("ID").ValueGeneratedOnAdd();
        builder.Property(x => x.PublicId).HasColumnName("PUBLIC_ID").HasDefaultValueSql("NEWID()").IsRequired();
        builder.Property(x => x.QueueDefinitionId).HasColumnName("QUEUE_DEFINITION_ID").IsRequired();
        builder.Property(x => x.InboxMessageId).HasColumnName("INBOX_MESSAGE_ID").IsRequired();
        builder.Property(x => x.MessageType).HasColumnName("MESSAGE_TYPE").HasMaxLength(200).IsUnicode(false).IsRequired();
        builder.Property(x => x.SchemaVersion).HasColumnName("SCHEMA_VERSION").IsRequired();
        builder.Property(x => x.Payload).HasColumnName("PAYLOAD").HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.IdempotencyKey).HasColumnName("IDEMPOTENCY_KEY").HasMaxLength(200).IsUnicode(false).IsRequired();
        builder.Property(x => x.CorrelationId).HasColumnName("CORRELATION_ID").HasMaxLength(100).IsUnicode(false);
        builder.Property(x => x.Priority).HasColumnName("PRIORITY").HasDefaultValue((short)50).IsRequired();
        builder.Property(x => x.Status).HasColumnName("STATUS").HasConversion<byte>().IsRequired();
        builder.Property(x => x.AttemptCount).HasColumnName("ATTEMPT_COUNT").HasDefaultValue(0).IsRequired();
        builder.Property(x => x.EnqueuedAtUtc).HasColumnName("ENQUEUED_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.DateTime).IsRequired();
        builder.Property(x => x.AvailableAtUtc).HasColumnName("AVAILABLE_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.DateTime).IsRequired();
        builder.Property(x => x.ClaimedAtUtc).HasColumnName("CLAIMED_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.NullableDateTime);
        builder.Property(x => x.LeaseExpiresAtUtc).HasColumnName("LEASE_EXPIRES_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.NullableDateTime);
        builder.Property(x => x.CompletedAtUtc).HasColumnName("COMPLETED_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.NullableDateTime);
        builder.Property(x => x.CancellationRequestedAtUtc).HasColumnName("CANCELLATION_REQUESTED_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.NullableDateTime);
        builder.Property(x => x.WorkerInstanceId).HasColumnName("WORKER_INSTANCE_ID");
        builder.Property(x => x.LockToken).HasColumnName("LOCK_TOKEN");
        builder.Property(x => x.LeaseGeneration).HasColumnName("LEASE_GENERATION").HasDefaultValue(0L).IsRequired();
        builder.Property(x => x.LastErrorCode).HasColumnName("LAST_ERROR_CODE").HasMaxLength(100).IsUnicode(false);
        builder.Property(x => x.LastErrorMessage).HasColumnName("LAST_ERROR_MESSAGE").HasMaxLength(2_000).IsUnicode();
        builder.Property(x => x.ReplayOfQueueItemId).HasColumnName("REPLAY_OF_QUEUE_ITEM_ID");
        builder.Property(x => x.RowVersion).HasColumnName("ROW_VERSION").IsRowVersion().IsConcurrencyToken();
        builder.HasOne(x => x.QueueDefinition).WithMany().HasForeignKey(x => x.QueueDefinitionId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_QUEUE_ITEM_QUEUE_DEFINITION");
        builder.HasOne(x => x.InboxMessage).WithOne(x => x.QueueItem).HasForeignKey<QueueItem>(x => x.InboxMessageId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_QUEUE_ITEM_INBOX_MESSAGE");
        builder.HasMany(x => x.Attempts).WithOne(x => x.QueueItem).HasForeignKey(x => x.QueueItemId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_QUEUE_ITEM_ATTEMPT_QUEUE_ITEM");
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_QUEUE_ITEM_PUBLIC_ID");
        builder.HasIndex(x => new { x.QueueDefinitionId, x.Status, x.AvailableAtUtc, x.Priority, x.EnqueuedAtUtc, x.Id })
            .HasFilter("[STATUS] IN (1, 2)")
            .HasDatabaseName("IX_QUEUE_ITEM_CLAIM");
        builder.HasIndex(x => new { x.Status, x.LeaseExpiresAtUtc })
            .HasFilter("[STATUS] = 2")
            .HasDatabaseName("IX_QUEUE_ITEM_EXPIRED_LEASE");
    }
}

internal sealed class QueueItemAttemptConfiguration : IEntityTypeConfiguration<QueueItemAttempt>
{
    public void Configure(EntityTypeBuilder<QueueItemAttempt> builder)
    {
        builder.ToTable("QUEUE_ITEM_ATTEMPT", "NQ");
        builder.HasKey(x => x.Id).HasName("PK_QUEUE_ITEM_ATTEMPT");
        builder.Property(x => x.Id).HasColumnName("ID").ValueGeneratedOnAdd();
        builder.Property(x => x.QueueItemId).HasColumnName("QUEUE_ITEM_ID").IsRequired();
        builder.Property(x => x.AttemptNumber).HasColumnName("ATTEMPT_NUMBER").IsRequired();
        builder.Property(x => x.WorkerInstanceId).HasColumnName("WORKER_INSTANCE_ID").IsRequired();
        builder.Property(x => x.LockToken).HasColumnName("LOCK_TOKEN").IsRequired();
        builder.Property(x => x.LeaseGeneration).HasColumnName("LEASE_GENERATION").IsRequired();
        builder.Property(x => x.Status).HasColumnName("STATUS").HasConversion<byte>().IsRequired();
        builder.Property(x => x.StartedAtUtc).HasColumnName("STARTED_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.DateTime).IsRequired();
        builder.Property(x => x.CompletedAtUtc).HasColumnName("COMPLETED_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.NullableDateTime);
        builder.Property(x => x.DurationMilliseconds).HasColumnName("DURATION_MILLISECONDS");
        builder.Property(x => x.ErrorCode).HasColumnName("ERROR_CODE").HasMaxLength(100).IsUnicode(false);
        builder.Property(x => x.ErrorMessage).HasColumnName("ERROR_MESSAGE").HasMaxLength(2_000).IsUnicode();
        builder.Property(x => x.ErrorDetail).HasColumnName("ERROR_DETAIL").HasMaxLength(8_000).IsUnicode();
        builder.HasIndex(x => new { x.QueueItemId, x.AttemptNumber }).IsUnique().HasDatabaseName("UX_QUEUE_ITEM_ATTEMPT_NUMBER");
    }
}

internal sealed class InboxMessageConfiguration : IEntityTypeConfiguration<InboxMessage>
{
    public void Configure(EntityTypeBuilder<InboxMessage> builder)
    {
        builder.ToTable("INBOX_MESSAGE", "NQ");
        builder.HasKey(x => x.Id).HasName("PK_INBOX_MESSAGE");
        builder.Property(x => x.Id).HasColumnName("ID").ValueGeneratedOnAdd();
        builder.Property(x => x.ProducerId).HasColumnName("PRODUCER_ID").IsRequired();
        builder.Property(x => x.IdempotencyKey).HasColumnName("IDEMPOTENCY_KEY").HasMaxLength(200).IsUnicode(false).IsRequired();
        builder.Property(x => x.QueueName).HasColumnName("QUEUE_NAME").HasMaxLength(100).IsUnicode(false).IsRequired();
        builder.Property(x => x.PayloadHash).HasColumnName("PAYLOAD_HASH").HasMaxLength(64).IsUnicode(false).IsRequired();
        builder.Property(x => x.Status).HasColumnName("STATUS").HasConversion<byte>().IsRequired();
        builder.Property(x => x.ReceivedAtUtc).HasColumnName("RECEIVED_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.DateTime).IsRequired();
        builder.Property(x => x.EnqueuedAtUtc).HasColumnName("ENQUEUED_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.NullableDateTime);
        builder.Property(x => x.RejectionReason).HasColumnName("REJECTION_REASON").HasMaxLength(1_000).IsUnicode();
        builder.Ignore(x => x.QueueItem);
        builder.HasIndex(x => new { x.ProducerId, x.IdempotencyKey }).IsUnique().HasDatabaseName("UX_INBOX_MESSAGE_IDEMPOTENCY");
    }
}
