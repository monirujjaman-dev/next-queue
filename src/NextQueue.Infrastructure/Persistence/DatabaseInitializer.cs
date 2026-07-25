using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NextQueue.Infrastructure.Identity;

namespace NextQueue.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    public static async Task InitializeDatabaseAsync(
        this IServiceProvider serviceProvider,
        IConfiguration configuration,
        bool applyMigrations,
        CancellationToken cancellationToken = default)
    {
        await using var scope = serviceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<NextQueueDbContext>();
        if (applyMigrations)
            await dbContext.Database.MigrateAsync(cancellationToken);

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
        foreach (var roleName in ApplicationRoles.All)
        {
            if (await roleManager.RoleExistsAsync(roleName)) continue;
            var role = new ApplicationRole(roleName)
            {
                Description = $"{roleName} role for Next Queue.",
                CreatedAtUtc = DateTime.UtcNow
            };
            var result = await roleManager.CreateAsync(role);
            if (!result.Succeeded && !await roleManager.RoleExistsAsync(roleName))
                throw new InvalidOperationException(string.Join("; ", result.Errors.Select(x => x.Description)));
        }

        var email = configuration["BootstrapAdmin:Email"];
        var password = configuration["BootstrapAdmin:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;

        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        if (await userManager.FindByEmailAsync(email) is not null) return;

        var admin = new ApplicationUser
        {
            Id = Guid.CreateVersion7(),
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            DisplayName = configuration["BootstrapAdmin:DisplayName"] ?? "Next Queue Administrator",
            IsActive = true,
            MustChangePassword = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        var createResult = await userManager.CreateAsync(admin, password);
        if (!createResult.Succeeded && await userManager.FindByEmailAsync(email) is null)
            throw new InvalidOperationException(string.Join("; ", createResult.Errors.Select(x => x.Description)));
        if (createResult.Succeeded)
            await userManager.AddToRoleAsync(admin, ApplicationRoles.Admin);
    }
}
