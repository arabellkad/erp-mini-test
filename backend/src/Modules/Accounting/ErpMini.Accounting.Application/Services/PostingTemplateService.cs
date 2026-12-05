using ErpMini.Accounting.Application.Abstractions;
using ErpMini.Accounting.Contracts;
using ErpMini.Accounting.Domain;
using ErpMini.Accounting.Domain.Templates;
using ErpMini.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace ErpMini.Accounting.Application.Services;

/// <summary>Predkontácie: company-wide posting templates, valid across fiscal years.</summary>
public sealed class PostingTemplateService(IAccountingDb db, ITenantContext tenant) : IPostingTemplateApi
{
    public async Task<IReadOnlyList<PostingTemplateDto>> ListAsync(string? agenda, bool includeInactive, CancellationToken ct)
    {
        var query = db.PostingTemplates.Include(t => t.Lines).Where(t => includeInactive || t.IsActive);
        if (!string.IsNullOrEmpty(agenda))
        {
            var parsed = Parse<TemplateAgenda>(agenda);
            query = query.Where(t => t.Agenda == parsed);
        }

        return (await query.ToListAsync(ct))
            .OrderBy(t => t.Agenda).ThenBy(t => t.Code, StringComparer.OrdinalIgnoreCase)
            .Select(t => t.ToDto()).ToList();
    }

    public Task<IReadOnlyList<PostingTemplateDto>> ListForAgendaAsync(string agenda, CancellationToken cancellationToken = default) =>
        ListAsync(agenda, includeInactive: false, cancellationToken);

    public async Task<PostingTemplateDto> GetAsync(Guid id, CancellationToken ct) => (await LoadAsync(id, ct)).ToDto();

    public async Task<PostingTemplateDto> CreateAsync(PostingTemplateRequest request, CancellationToken ct)
    {
        var (agenda, lines) = ParseRequest(request);
        await EnsureUniqueCodeAsync(request.Code, exceptId: null, ct);
        await EnsureAccountsExistAsync(lines, ct);

        var template = PostingTemplate.Create(tenant.RequiredCompanyId, request.Code, Mapping.ToLocalized(request.Names),
            agenda, request.DocumentType, request.Description, request.VatRate, lines, request.IsActive);

        db.PostingTemplates.Add(template);
        await db.SaveChangesAsync(ct);
        return template.ToDto();
    }

    public async Task<PostingTemplateDto> UpdateAsync(Guid id, PostingTemplateRequest request, CancellationToken ct)
    {
        var template = await LoadAsync(id, ct);
        var (agenda, lines) = ParseRequest(request);
        await EnsureUniqueCodeAsync(request.Code, exceptId: id, ct);
        await EnsureAccountsExistAsync(lines, ct);

        template.Update(request.Code, Mapping.ToLocalized(request.Names), agenda, request.DocumentType,
            request.Description, request.VatRate, request.IsActive, lines);
        await db.SaveChangesAsync(ct);
        return template.ToDto();
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        db.PostingTemplates.Remove(await LoadAsync(id, ct));
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Adds the standard templates whose codes the company does not have yet.</summary>
    public async Task<IReadOnlyList<PostingTemplateDto>> AddStandardAsync(CancellationToken ct)
    {
        await AddMissingStandardAsync(ct);
        await db.SaveChangesAsync(ct);
        return await ListAsync(agenda: null, includeInactive: true, ct);
    }

    /// <summary>Stages the missing standard templates without saving (also used when the first fiscal year is created).</summary>
    internal async Task AddMissingStandardAsync(CancellationToken ct)
    {
        var existing = (await db.PostingTemplates.Select(t => t.Code).ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        db.PostingTemplates.AddRange(StandardPostingTemplates.All
            .Where(d => !existing.Contains(d.Code))
            .Select(d => StandardPostingTemplates.Create(tenant.RequiredCompanyId, d)));
    }

    public async Task<AppliedPostingTemplateDto> ApplyAsync(Guid templateId, ApplyPostingTemplateRequest request, CancellationToken cancellationToken = default)
    {
        var template = await LoadAsync(templateId, cancellationToken);
        var applied = template.Apply(request.Amount, request.AmountIncludesVat, request.VatRate);
        return new AppliedPostingTemplateDto(
            template.Id,
            template.Code,
            template.DocumentType,
            template.Description ?? template.Names.Get(Mapping.Language),
            applied.VatRate,
            applied.Base,
            applied.Vat,
            applied.Total,
            applied.Lines.Select(l => new JournalLineRequest(
                l.AccountNumber,
                l.Side == EntrySide.Debit ? l.Amount ?? 0 : 0,
                l.Side == EntrySide.Credit ? l.Amount ?? 0 : 0,
                l.Text)).ToList());
    }

    private static (TemplateAgenda Agenda, List<PostingTemplateLineInput> Lines) ParseRequest(PostingTemplateRequest request) =>
        (Parse<TemplateAgenda>(request.Agenda),
            request.Lines.Select(l => new PostingTemplateLineInput(
                l.AccountNumber, Parse<EntrySide>(l.Side), Parse<TemplateAmount>(l.Amount), l.Text)).ToList());

    private static T Parse<T>(string value) where T : struct, Enum =>
        Enum.TryParse<T>(value, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) && !int.TryParse(value, out _)
            ? parsed
            : throw new DomainException(AccountingErrors.Template.InvalidAgenda);

    private async Task EnsureUniqueCodeAsync(string code, Guid? exceptId, CancellationToken ct)
    {
        var normalized = code.Trim().ToLower();
        var taken = await db.PostingTemplates.AnyAsync(t => t.Code.ToLower() == normalized && t.Id != exceptId, ct);
        Guard.Against(taken, AccountingErrors.Template.DuplicateCode);
    }

    /// <summary>
    /// Checks the line accounts against the chart of the latest fiscal year (templates outlive fiscal
    /// years, so this is the best available chart). Whether an account is postable — e.g. a synthetic
    /// account that later gets analytic accounts — is checked when the entry is posted.
    /// </summary>
    private async Task EnsureAccountsExistAsync(IReadOnlyList<PostingTemplateLineInput> lines, CancellationToken ct)
    {
        var latest = await db.FiscalYears.OrderByDescending(y => y.StartDate).Select(y => (Guid?)y.Id).FirstOrDefaultAsync(ct);
        if (latest is null)
        {
            return;
        }

        var numbers = lines.Select(l => l.AccountNumber).Distinct().ToList();
        var known = await db.Accounts.Where(a => a.FiscalYearId == latest && numbers.Contains(a.Number))
            .Select(a => a.Number).ToListAsync(ct);
        var missing = numbers.FirstOrDefault(n => !known.Contains(n));
        Guard.Against(missing is not null, AccountingErrors.Account.NotFound, new Dictionary<string, object?> { ["account"] = missing });
    }

    private async Task<PostingTemplate> LoadAsync(Guid id, CancellationToken ct) =>
        await db.PostingTemplates.Include(t => t.Lines).SingleOrDefaultAsync(t => t.Id == id, ct)
        ?? throw new DomainException(AccountingErrors.Template.NotFound);
}
