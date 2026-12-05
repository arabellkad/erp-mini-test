using ErpMini.SharedKernel;

namespace ErpMini.Accounting.Domain.Tax;

/// <summary>
/// The kind of VAT rate, as the law names them. The percentage behind a kind comes from the
/// country pack and depends on the date, so a predkontácia keeps working when a country changes
/// its rates (ADR 0005).
/// </summary>
public enum VatRateKind
{
    /// <summary>Základná sadzba / základní sazba.</summary>
    Standard = 0,

    /// <summary>First reduced rate (prvá znížená / snížená sazba).</summary>
    Reduced = 1,

    /// <summary>Second reduced rate (druhá znížená sadzba).</summary>
    SecondReduced = 2,

    /// <summary>0 %.</summary>
    Zero = 3,

    /// <summary>A fixed percentage stored on the template, e.g. a foreign rate.</summary>
    Custom = 4,
}

/// <summary>A rate valid from <see cref="ValidFrom"/> to <see cref="ValidTo"/> (inclusive; null = open).</summary>
public sealed record VatRate(VatRateKind Kind, decimal Rate, DateOnly? ValidFrom = null, DateOnly? ValidTo = null)
{
    public bool IsValidOn(DateOnly date) => (ValidFrom is null || date >= ValidFrom) && (ValidTo is null || date <= ValidTo);
}

/// <summary>A country's VAT rates over time.</summary>
public sealed class VatRateTable(IEnumerable<VatRate> rates)
{
    public IReadOnlyList<VatRate> All { get; } = rates.ToList();

    /// <summary>Rates valid on <paramref name="date"/>, one per kind.</summary>
    public IReadOnlyList<VatRate> ValidOn(DateOnly date) => All.Where(r => r.IsValidOn(date)).OrderBy(r => r.Kind).ToList();

    public decimal RateFor(VatRateKind kind, DateOnly date) =>
        All.FirstOrDefault(r => r.Kind == kind && r.IsValidOn(date))?.Rate
        ?? throw new DomainException(AccountingErrors.Template.VatRateNotFound);
}
