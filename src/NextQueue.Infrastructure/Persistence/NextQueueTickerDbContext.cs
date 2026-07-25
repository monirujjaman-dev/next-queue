using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using TickerQ.EntityFrameworkCore.DbContextFactory;
using TickerQ.Utilities.Entities;

namespace NextQueue.Infrastructure.Persistence;

public sealed class NextQueueTickerDbContext(DbContextOptions options)
    : TickerQDbContext<TimeTickerEntity, CronTickerEntity>(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            entityType.SetSchema("TICKER");
    }
}

public sealed class NextQueueTickerDbContextFactory
    : IDesignTimeDbContextFactory<NextQueueTickerDbContext>
{
    public NextQueueTickerDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<NextQueueTickerDbContext>()
            .UseSqlServer(
                "Server=localhost,1433;Database=NextQueue;User Id=sa;Password=DesignTime_Only_123!;TrustServerCertificate=True;",
                sql => sql.MigrationsAssembly(typeof(NextQueueTickerDbContext).Assembly.FullName))
            .Options;
        return new NextQueueTickerDbContext(options);
    }
}
