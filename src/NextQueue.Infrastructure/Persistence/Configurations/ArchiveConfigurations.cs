using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextQueue.Domain.Queues;

namespace NextQueue.Infrastructure.Persistence.Configurations;

internal sealed class ArchivedQueueItemConfiguration : IEntityTypeConfiguration<ArchivedQueueItem>
{
    public void Configure(EntityTypeBuilder<ArchivedQueueItem> builder)
    {
        builder.ToTable("QUEUE_ITEM_ARCHIVE", "NQ");
        builder.HasKey(x => x.Id).HasName("PK_QUEUE_ITEM_ARCHIVE");
        builder.Property(x => x.Id).HasColumnName("ID").ValueGeneratedNever();
        builder.Property(x => x.PublicId).HasColumnName("PUBLIC_ID").IsRequired();
        builder.Property(x => x.QueueDefinitionId).HasColumnName("QUEUE_DEFINITION_ID").IsRequired();
        builder.Property(x => x.QueueName).HasColumnName("QUEUE_NAME").HasMaxLength(100).IsUnicode(false).IsRequired();
        builder.Property(x => x.MessageType).HasColumnName("MESSAGE_TYPE").HasMaxLength(200).IsUnicode(false).IsRequired();
        builder.Property(x => x.SchemaVersion).HasColumnName("SCHEMA_VERSION").IsRequired();
        builder.Property(x => x.Payload).HasColumnName("PAYLOAD").HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.IdempotencyKey).HasColumnName("IDEMPOTENCY_KEY").HasMaxLength(200).IsUnicode(false).IsRequired();
        builder.Property(x => x.CorrelationId).HasColumnName("CORRELATION_ID").HasMaxLength(100).IsUnicode(false);
        builder.Property(x => x.Status).HasColumnName("STATUS").HasConversion<byte>().IsRequired();
        builder.Property(x => x.AttemptCount).HasColumnName("ATTEMPT_COUNT").IsRequired();
        builder.Property(x => x.EnqueuedAtUtc).HasColumnName("ENQUEUED_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.DateTime).IsRequired();
        builder.Property(x => x.CompletedAtUtc).HasColumnName("COMPLETED_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.NullableDateTime);
        builder.Property(x => x.ArchivedAtUtc).HasColumnName("ARCHIVED_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.DateTime).IsRequired();
        builder.Property(x => x.LastErrorCode).HasColumnName("LAST_ERROR_CODE").HasMaxLength(100).IsUnicode(false);
        builder.Property(x => x.LastErrorMessage).HasColumnName("LAST_ERROR_MESSAGE").HasMaxLength(2_000).IsUnicode();
        builder.Property(x => x.ReplayOfQueueItemId).HasColumnName("REPLAY_OF_QUEUE_ITEM_ID");
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_QUEUE_ITEM_ARCHIVE_PUBLIC_ID");
        builder.HasIndex(x => new { x.QueueDefinitionId, x.CompletedAtUtc }).HasDatabaseName("IX_QUEUE_ITEM_ARCHIVE_QUEUE_COMPLETED");
    }
}

internal sealed class ArchivedQueueItemAttemptConfiguration : IEntityTypeConfiguration<ArchivedQueueItemAttempt>
{
    public void Configure(EntityTypeBuilder<ArchivedQueueItemAttempt> builder)
    {
        builder.ToTable("QUEUE_ITEM_ATTEMPT_ARCHIVE", "NQ");
        builder.HasKey(x => x.Id).HasName("PK_QUEUE_ITEM_ATTEMPT_ARCHIVE");
        builder.Property(x => x.Id).HasColumnName("ID").ValueGeneratedNever();
        builder.Property(x => x.ArchivedQueueItemId).HasColumnName("QUEUE_ITEM_ARCHIVE_ID").IsRequired();
        builder.Property(x => x.AttemptNumber).HasColumnName("ATTEMPT_NUMBER").IsRequired();
        builder.Property(x => x.WorkerInstanceId).HasColumnName("WORKER_INSTANCE_ID").IsRequired();
        builder.Property(x => x.Status).HasColumnName("STATUS").HasConversion<byte>().IsRequired();
        builder.Property(x => x.StartedAtUtc).HasColumnName("STARTED_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.DateTime).IsRequired();
        builder.Property(x => x.CompletedAtUtc).HasColumnName("COMPLETED_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.NullableDateTime);
        builder.Property(x => x.DurationMilliseconds).HasColumnName("DURATION_MILLISECONDS");
        builder.Property(x => x.ErrorCode).HasColumnName("ERROR_CODE").HasMaxLength(100).IsUnicode(false);
        builder.Property(x => x.ErrorMessage).HasColumnName("ERROR_MESSAGE").HasMaxLength(2_000).IsUnicode();
        builder.HasOne(x => x.ArchivedQueueItem).WithMany(x => x.Attempts).HasForeignKey(x => x.ArchivedQueueItemId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_QUEUE_ITEM_ATTEMPT_ARCHIVE_ITEM");
    }
}
