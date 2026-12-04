namespace ErpMini.SharedKernel;

/// <summary>Marks an entity that belongs to one company (účtovná jednotka / tenant).</summary>
public interface ITenantOwned
{
    Guid CompanyId { get; }
}

/// <summary>The company the current request works with.</summary>
public interface ITenantContext
{
    /// <summary>Active company id, or <c>null</c> when the request is not scoped to a company.</summary>
    Guid? CompanyId { get; }

    Guid RequiredCompanyId => CompanyId
        ?? throw new DomainException(Errors.Tenant.NotSelected);
}

/// <summary>The authenticated user of the current request.</summary>
public interface ICurrentUser
{
    Guid? UserId { get; }

    Guid RequiredUserId => UserId ?? throw new DomainException(Errors.Auth.NotAuthenticated);
}

public interface IClock
{
    DateTimeOffset UtcNow { get; }
    DateOnly Today => DateOnly.FromDateTime(UtcNow.UtcDateTime);
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
