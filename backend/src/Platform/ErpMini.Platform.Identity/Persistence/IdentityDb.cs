using ErpMini.Platform.Identity.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ErpMini.Platform.Identity.Persistence;

public sealed class IdentityDb(DbContextOptions<IdentityDb> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
    public const string Schema = "identity";

    public DbSet<Company> Companies => Set<Company>();
    public DbSet<CompanyMembership> CompanyMemberships => Set<CompanyMembership>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(Schema);

        builder.Entity<AppUser>(b =>
        {
            b.Property(x => x.DisplayName).HasMaxLength(200);
            b.Property(x => x.PreferredLanguage).HasMaxLength(10);
        });

        builder.Entity<Company>(b =>
        {
            b.ToTable("companies");
            b.Property(x => x.Name).HasMaxLength(200);
            b.Property(x => x.Ico).HasMaxLength(12);
            b.Property(x => x.Dic).HasMaxLength(12);
            b.Property(x => x.IcDph).HasMaxLength(14);
            b.Property(x => x.Street).HasMaxLength(200);
            b.Property(x => x.City).HasMaxLength(100);
            b.Property(x => x.PostalCode).HasMaxLength(10);
            b.Property(x => x.Country).HasMaxLength(2);
            b.Property(x => x.BaseCurrency).HasMaxLength(3);
        });

        builder.Entity<CompanyMembership>(b =>
        {
            b.ToTable("company_memberships");
            b.HasIndex(x => new { x.UserId, x.CompanyId }).IsUnique();
            b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<RefreshToken>(b =>
        {
            b.ToTable("refresh_tokens");
            b.Property(x => x.TokenHash).HasMaxLength(64);
            b.HasIndex(x => x.TokenHash).IsUnique();
            b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
