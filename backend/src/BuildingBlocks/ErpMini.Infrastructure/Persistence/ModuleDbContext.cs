using System.Linq.Expressions;
using ErpMini.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace ErpMini.Infrastructure.Persistence;

/// <summary>
/// Base DbContext for a module. Each module owns one PostgreSQL schema and never touches
/// another module's tables. Tenant-owned entities are filtered by the active company and
/// get their <c>CompanyId</c> checked on save, so one company can never write into another.
/// </summary>
public abstract class ModuleDbContext(DbContextOptions options, ITenantContext tenant) : DbContext(options)
{
    public const string TenantFilter = "Tenant";

    /// <summary>The module's PostgreSQL schema, e.g. <c>accounting</c>.</summary>
    protected abstract string Schema { get; }

    /// <summary>Referenced by the global query filters; evaluated per query.</summary>
    protected Guid? CurrentCompanyId => tenant.CompanyId;

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    /// <summary>Configures the module's entities. Tenant filters are added afterwards.</summary>
    protected abstract void ConfigureModule(ModelBuilder modelBuilder);

    protected sealed override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
        ConfigureModule(modelBuilder);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            // Ids are generated in the domain (UUIDv7). Telling EF they are never store-generated
            // makes new child entities (e.g. replaced journal lines) tracked as Added, not Modified.
            if (typeof(Entity).IsAssignableFrom(entityType.ClrType))
            {
                modelBuilder.Entity(entityType.ClrType).Property(nameof(Entity.Id)).ValueGeneratedNever();
            }

            if (typeof(AggregateRoot).IsAssignableFrom(entityType.ClrType))
            {
                modelBuilder.Entity(entityType.ClrType).Ignore(nameof(AggregateRoot.DomainEvents));
            }

            if (typeof(ITenantOwned).IsAssignableFrom(entityType.ClrType) && entityType.BaseType is null)
            {
                modelBuilder.Entity(entityType.ClrType)
                    .HasQueryFilter(TenantFilter, BuildTenantFilter(entityType.ClrType))
                    .HasIndex(nameof(ITenantOwned.CompanyId));
            }
        }
    }

    private LambdaExpression BuildTenantFilter(Type type)
    {
        // e => e.CompanyId == this.CurrentCompanyId
        var parameter = Expression.Parameter(type, "e");
        var companyId = Expression.Convert(
            Expression.Property(parameter, nameof(ITenantOwned.CompanyId)), typeof(Guid?));
        var current = Expression.Property(Expression.Constant(this), nameof(CurrentCompanyId));
        return Expression.Lambda(Expression.Equal(companyId, current), parameter);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        foreach (var entry in ChangeTracker.Entries<ITenantOwned>())
        {
            if (entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
                && entry.Entity.CompanyId != tenant.CompanyId)
            {
                throw new DomainException(Errors.Tenant.NotMember);
            }
        }

        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }
}
