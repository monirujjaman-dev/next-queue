using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace NextQueue.Infrastructure.Persistence;

public sealed class NextQueueDbContextFactory : IDesignTimeDbContextFactory<NextQueueDbContext>
{
    public NextQueueDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<NextQueueDbContext>()
            .UseSqlServer(
                "Server=localhost,1433;Database=NextQueue;User Id=sa;Password=DesignTime_Only_123!;TrustServerCertificate=True;",
                sql => sql.MigrationsAssembly(typeof(NextQueueDbContext).Assembly.FullName))
            .Options;
        return new NextQueueDbContext(options);
    }
}
