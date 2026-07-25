using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextQueue.Infrastructure.Identity;

namespace NextQueue.Infrastructure.Persistence.Configurations;

internal sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.ToTable("USER", "AUTH");
        builder.HasKey(x => x.Id).HasName("PK_USER");
        builder.Property(x => x.Id).HasColumnName("ID").ValueGeneratedNever();
        builder.Property(x => x.UserName).HasColumnName("USER_NAME").HasMaxLength(256);
        builder.Property(x => x.NormalizedUserName).HasColumnName("NORMALIZED_USER_NAME").HasMaxLength(256);
        builder.Property(x => x.Email).HasColumnName("EMAIL").HasMaxLength(256);
        builder.Property(x => x.NormalizedEmail).HasColumnName("NORMALIZED_EMAIL").HasMaxLength(256);
        builder.Property(x => x.EmailConfirmed).HasColumnName("EMAIL_CONFIRMED").IsRequired();
        builder.Property(x => x.PasswordHash).HasColumnName("PASSWORD_HASH").HasMaxLength(2_000);
        builder.Property(x => x.SecurityStamp).HasColumnName("SECURITY_STAMP").HasMaxLength(256);
        builder.Property(x => x.ConcurrencyStamp).HasColumnName("CONCURRENCY_STAMP").HasMaxLength(256).IsConcurrencyToken();
        builder.Property(x => x.PhoneNumber).HasColumnName("PHONE_NUMBER").HasMaxLength(50);
        builder.Property(x => x.PhoneNumberConfirmed).HasColumnName("PHONE_NUMBER_CONFIRMED").IsRequired();
        builder.Property(x => x.TwoFactorEnabled).HasColumnName("TWO_FACTOR_ENABLED").IsRequired();
        builder.Property(x => x.LockoutEnd).HasColumnName("LOCKOUT_END");
        builder.Property(x => x.LockoutEnabled).HasColumnName("LOCKOUT_ENABLED").IsRequired();
        builder.Property(x => x.AccessFailedCount).HasColumnName("ACCESS_FAILED_COUNT").IsRequired();
        builder.Property(x => x.DisplayName).HasColumnName("DISPLAY_NAME").HasMaxLength(150).IsUnicode().IsRequired();
        builder.Property(x => x.IsActive).HasColumnName("IS_ACTIVE").HasDefaultValue(true).IsRequired();
        builder.Property(x => x.MustChangePassword).HasColumnName("MUST_CHANGE_PASSWORD").IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnName("CREATED_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.DateTime).IsRequired();
        builder.Property(x => x.LastLoginAtUtc).HasColumnName("LAST_LOGIN_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.NullableDateTime);
        builder.Property(x => x.RowVersion).HasColumnName("ROW_VERSION").IsRowVersion().IsConcurrencyToken();
        builder.HasIndex(x => x.NormalizedUserName).IsUnique().HasDatabaseName("UX_USER_NORMALIZED_USER_NAME");
        builder.HasIndex(x => x.NormalizedEmail).HasDatabaseName("IX_USER_NORMALIZED_EMAIL");
    }
}

internal sealed class ApplicationRoleConfiguration : IEntityTypeConfiguration<ApplicationRole>
{
    public void Configure(EntityTypeBuilder<ApplicationRole> builder)
    {
        builder.ToTable("ROLE", "AUTH");
        builder.HasKey(x => x.Id).HasName("PK_ROLE");
        builder.Property(x => x.Id).HasColumnName("ID").ValueGeneratedNever();
        builder.Property(x => x.Name).HasColumnName("NAME").HasMaxLength(256);
        builder.Property(x => x.NormalizedName).HasColumnName("NORMALIZED_NAME").HasMaxLength(256);
        builder.Property(x => x.ConcurrencyStamp).HasColumnName("CONCURRENCY_STAMP").HasMaxLength(256).IsConcurrencyToken();
        builder.Property(x => x.Description).HasColumnName("DESCRIPTION").HasMaxLength(500).IsUnicode();
        builder.Property(x => x.CreatedAtUtc).HasColumnName("CREATED_AT_UTC").HasColumnType("datetime2(7)").HasConversion(UtcValueConverters.DateTime).IsRequired();
        builder.HasIndex(x => x.NormalizedName).IsUnique().HasDatabaseName("UX_ROLE_NORMALIZED_NAME");
    }
}

internal sealed class IdentityUserClaimConfiguration : IEntityTypeConfiguration<IdentityUserClaim<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserClaim<Guid>> builder)
    {
        builder.ToTable("USER_CLAIM", "AUTH");
        builder.HasKey(x => x.Id).HasName("PK_USER_CLAIM");
        builder.Property(x => x.Id).HasColumnName("ID").ValueGeneratedOnAdd();
        builder.Property(x => x.UserId).HasColumnName("USER_ID").IsRequired();
        builder.Property(x => x.ClaimType).HasColumnName("CLAIM_TYPE").HasMaxLength(256);
        builder.Property(x => x.ClaimValue).HasColumnName("CLAIM_VALUE").HasMaxLength(2_000);
    }
}

internal sealed class IdentityUserLoginConfiguration : IEntityTypeConfiguration<IdentityUserLogin<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserLogin<Guid>> builder)
    {
        builder.ToTable("USER_LOGIN", "AUTH");
        builder.HasKey(x => new { x.LoginProvider, x.ProviderKey }).HasName("PK_USER_LOGIN");
        builder.Property(x => x.LoginProvider).HasColumnName("LOGIN_PROVIDER").HasMaxLength(128).IsRequired();
        builder.Property(x => x.ProviderKey).HasColumnName("PROVIDER_KEY").HasMaxLength(128).IsRequired();
        builder.Property(x => x.ProviderDisplayName).HasColumnName("PROVIDER_DISPLAY_NAME").HasMaxLength(256);
        builder.Property(x => x.UserId).HasColumnName("USER_ID").IsRequired();
    }
}

internal sealed class IdentityUserTokenConfiguration : IEntityTypeConfiguration<IdentityUserToken<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserToken<Guid>> builder)
    {
        builder.ToTable("USER_TOKEN", "AUTH");
        builder.HasKey(x => new { x.UserId, x.LoginProvider, x.Name }).HasName("PK_USER_TOKEN");
        builder.Property(x => x.UserId).HasColumnName("USER_ID").IsRequired();
        builder.Property(x => x.LoginProvider).HasColumnName("LOGIN_PROVIDER").HasMaxLength(128).IsRequired();
        builder.Property(x => x.Name).HasColumnName("NAME").HasMaxLength(128).IsRequired();
        builder.Property(x => x.Value).HasColumnName("VALUE").HasMaxLength(2_000);
    }
}

internal sealed class IdentityUserRoleConfiguration : IEntityTypeConfiguration<IdentityUserRole<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserRole<Guid>> builder)
    {
        builder.ToTable("USER_ROLE", "AUTH");
        builder.HasKey(x => new { x.UserId, x.RoleId }).HasName("PK_USER_ROLE");
        builder.Property(x => x.UserId).HasColumnName("USER_ID").IsRequired();
        builder.Property(x => x.RoleId).HasColumnName("ROLE_ID").IsRequired();
    }
}

internal sealed class IdentityRoleClaimConfiguration : IEntityTypeConfiguration<IdentityRoleClaim<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityRoleClaim<Guid>> builder)
    {
        builder.ToTable("ROLE_CLAIM", "AUTH");
        builder.HasKey(x => x.Id).HasName("PK_ROLE_CLAIM");
        builder.Property(x => x.Id).HasColumnName("ID").ValueGeneratedOnAdd();
        builder.Property(x => x.RoleId).HasColumnName("ROLE_ID").IsRequired();
        builder.Property(x => x.ClaimType).HasColumnName("CLAIM_TYPE").HasMaxLength(256);
        builder.Property(x => x.ClaimValue).HasColumnName("CLAIM_VALUE").HasMaxLength(2_000);
    }
}

internal sealed class DataProtectionKeyConfiguration : IEntityTypeConfiguration<DataProtectionKey>
{
    public void Configure(EntityTypeBuilder<DataProtectionKey> builder)
    {
        builder.ToTable("DATA_PROTECTION_KEY", "AUTH");
        builder.HasKey(x => x.Id).HasName("PK_DATA_PROTECTION_KEY");
        builder.Property(x => x.Id).HasColumnName("ID").ValueGeneratedOnAdd();
        builder.Property(x => x.FriendlyName).HasColumnName("FRIENDLY_NAME").HasMaxLength(512).IsUnicode();
        builder.Property(x => x.Xml).HasColumnName("XML").HasColumnType("nvarchar(max)");
    }
}
