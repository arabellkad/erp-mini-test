namespace ErpMini.Accounting.Contracts;

/// <summary>
/// The way other modules (inventory, payroll, …) post to accounting. They depend only on this
/// contract. The entry is posted at once, and <see cref="JournalEntryRequest.ExternalReference"/>
/// links it back to the source document (e.g. <c>payroll:run/2026-03</c>).
/// </summary>
public interface IJournalPostingApi
{
    Task<JournalEntryDto> PostAsync(JournalEntryRequest request, CancellationToken cancellationToken = default);
}
