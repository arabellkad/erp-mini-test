namespace ErpMini.Accounting.Contracts;

/// <summary>
/// Predkontácie for features built on the journal (invoices, bank statements, cash vouchers, or
/// other modules). Each lists the templates of its agenda and applies the chosen one to a document
/// amount, then posts the lines through <see cref="IJournalPostingApi"/>.
/// </summary>
public interface IPostingTemplateApi
{
    /// <summary>Active templates of an agenda (<c>general</c>, <c>purchaseInvoice</c>, <c>salesInvoice</c>, <c>bank</c>, <c>cash</c>).</summary>
    Task<IReadOnlyList<PostingTemplateDto>> ListForAgendaAsync(string agenda, CancellationToken cancellationToken = default);

    Task<AppliedPostingTemplateDto> ApplyAsync(Guid templateId, ApplyPostingTemplateRequest request, CancellationToken cancellationToken = default);
}
