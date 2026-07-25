using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using NextQueue.Domain.Auditing;
using NextQueue.Domain.Operations;
using NextQueue.Domain.Queues;
using NextQueue.Infrastructure.Identity;

namespace NextQueue.Infrastructure.Persistence;

public sealed class NextQueueDbContext(
    DbContextOptions<NextQueueDbContext> options)
    : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>(options), IDataProtectionKeyContext
{
    public DbSet<QueueDefinition> QueueDefinitions => Set<QueueDefinition>();
    public DbSet<QueueItem> QueueItems => Set<QueueItem>();
    public DbSet<QueueItemAttempt> QueueItemAttempts => Set<QueueItemAttempt>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<ArchivedQueueItem> ArchivedQueueItems => Set<ArchivedQueueItem>();
    public DbSet<ArchivedQueueItemAttempt> ArchivedQueueItemAttempts => Set<ArchivedQueueItemAttempt>();
    public DbSet<WorkerInstance> WorkerInstances => Set<WorkerInstance>();
    public DbSet<QueueMetric> QueueMetrics => Set<QueueMetric>();
    public DbSet<ApiClient> ApiClients => Set<ApiClient>();
    public DbSet<ApiClientQueueScope> ApiClientQueueScopes => Set<ApiClientQueueScope>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<UserEventLog> UserEventLogs => Set<UserEventLog>();
    public DbSet<DataProtectionKey> DataProtectionKeys { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(NextQueueDbContext).Assembly);
    }
}
