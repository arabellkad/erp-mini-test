using ErpMini.Accounting.Domain.Accounts;
using static ErpMini.Accounting.Domain.Templates.EntrySide;
using static ErpMini.Accounting.Domain.Templates.TemplateAmount;

namespace ErpMini.Accounting.Domain.Templates;

/// <summary>
/// Standard predkontácie for a Slovak company (VAT payer, 23 % base rate). A company gets them
/// with its first fiscal year and can edit, deactivate or delete them like its own templates.
/// All accounts are synthetic accounts of the standard účtová osnova.
/// </summary>
public static class StandardPostingTemplates
{
    public const decimal BaseVatRate = 23m;

    public sealed record Definition(
        string Code,
        LocalizedText Names,
        TemplateAgenda Agenda,
        string DocumentType,
        decimal? VatRate,
        IReadOnlyList<PostingTemplateLineInput> Lines);

    public static readonly IReadOnlyList<Definition> All =
    [
        // Záväzky – došlé faktúry
        Purchase("DF-MAT", "Nákup materiálu na sklad", "Material purchase (to stock)", "112"),
        Purchase("DF-SPM", "Nákup spotrebného materiálu", "Consumables purchase", "501"),
        Purchase("DF-TOV", "Nákup tovaru na sklad", "Goods purchase (to stock)", "132"),
        Purchase("DF-SLU", "Nákup služieb", "Services purchase", "518"),
        Purchase("DF-ENE", "Energie", "Energy", "502"),
        Purchase("DF-OPR", "Opravy a udržiavanie", "Repairs and maintenance", "511"),
        Purchase("DF-DHM", "Obstaranie dlhodobého hmotného majetku", "Acquisition of fixed assets", "042"),
        Template("DF-BEZ", "Nákup služieb bez DPH", "Services purchase without VAT", TemplateAgenda.PurchaseInvoice, "DF", null,
            Line("518", Debit, Total), Line("321", Credit, Total)),

        // Pohľadávky – odoslané faktúry
        Sale("OF-SLU", "Tržby za služby", "Sales of services", "602"),
        Sale("OF-TOV", "Tržby za tovar", "Sales of goods", "604"),
        Sale("OF-VYR", "Tržby za vlastné výrobky", "Sales of own products", "601"),
        Template("OF-BEZ", "Tržby za služby bez DPH", "Sales of services without VAT", TemplateAgenda.SalesInvoice, "OF", null,
            Line("311", Debit, Total), Line("602", Credit, Total)),

        // Bankové výpisy
        Bank("BV-DF", "Úhrada došlej faktúry", "Payment of a received invoice", "321", Debit),
        Bank("BV-OF", "Úhrada od odberateľa", "Payment from a customer", "311", Credit),
        Bank("BV-POP", "Bankové poplatky", "Bank fees", "568", Debit),
        Bank("BV-URO", "Prijaté úroky", "Interest received", "662", Credit),
        Bank("BV-VYB", "Výber hotovosti do pokladne", "Cash withdrawal for the cash desk", "261", Debit),
        Bank("BV-DPH", "Úhrada DPH", "VAT payment", "343", Debit),
        Bank("BV-MZD", "Výplata miezd", "Salary payment", "331", Debit),
        Bank("BV-POI", "Úhrada poistného", "Social and health insurance payment", "336", Debit),

        // Pokladňa
        Template("PD-VKL", "Príjem hotovosti z banky", "Cash received from the bank", TemplateAgenda.Cash, "PD", null,
            Line("211", Debit, Total), Line("261", Credit, Total)),
        Template("PD-NAK", "Nákup v hotovosti", "Cash purchase", TemplateAgenda.Cash, "PD", BaseVatRate,
            Line("501", Debit, Base), Line("343", Debit, Vat), Line("211", Credit, Total)),
        Template("PD-TRZ", "Tržba v hotovosti", "Cash sale", TemplateAgenda.Cash, "PD", BaseVatRate,
            Line("211", Debit, Total), Line("604", Credit, Base), Line("343", Credit, Vat)),
        Template("PD-CES", "Cestovné náhrady", "Travel expenses", TemplateAgenda.Cash, "PD", null,
            Line("512", Debit, Total), Line("211", Credit, Total)),

        // Interné doklady
        Template("ID-MZD", "Predpis miezd", "Payroll accrual", TemplateAgenda.General, "ID", null,
            Line("521", Debit, Total), Line("331", Credit, Total)),
        Template("ID-ODV", "Odvody zamestnávateľa", "Employer's social contributions", TemplateAgenda.General, "ID", null,
            Line("524", Debit, Total), Line("336", Credit, Total)),
        Template("ID-ODP", "Odpisy hnuteľného majetku", "Depreciation of movable assets", TemplateAgenda.General, "ID", null,
            Line("551", Debit, Total), Line("082", Credit, Total)),
    ];

    public static PostingTemplate Create(Guid companyId, Definition d) =>
        PostingTemplate.Create(companyId, d.Code, new LocalizedText(d.Names), d.Agenda, d.DocumentType, null, d.VatRate, d.Lines);

    /// <summary>Došlá faktúra: expense or asset + input VAT against 321 Dodávatelia.</summary>
    private static Definition Purchase(string code, string sk, string en, string account) =>
        Template(code, sk, en, TemplateAgenda.PurchaseInvoice, "DF", BaseVatRate,
            Line(account, Debit, Base), Line("343", Debit, Vat), Line("321", Credit, Total));

    /// <summary>Odoslaná faktúra: 311 Odberatelia against revenue + output VAT.</summary>
    private static Definition Sale(string code, string sk, string en, string account) =>
        Template(code, sk, en, TemplateAgenda.SalesInvoice, "OF", BaseVatRate,
            Line("311", Debit, Total), Line(account, Credit, Base), Line("343", Credit, Vat));

    /// <summary>Bank movement: <paramref name="account"/> on <paramref name="side"/>, 221 Bankové účty on the other.</summary>
    private static Definition Bank(string code, string sk, string en, string account, EntrySide side) =>
        Template(code, sk, en, TemplateAgenda.Bank, "BV", null,
            side == Debit ? Line(account, Debit, Total) : Line("221", Debit, Total),
            side == Debit ? Line("221", Credit, Total) : Line(account, Credit, Total));

    private static Definition Template(
        string code, string sk, string en, TemplateAgenda agenda, string documentType, decimal? vatRate,
        params PostingTemplateLineInput[] lines) =>
        new(code, new LocalizedText { ["sk"] = sk, ["en"] = en }, agenda, documentType, vatRate, lines);

    private static PostingTemplateLineInput Line(string account, EntrySide side, TemplateAmount amount) =>
        new(account, side, amount, null);
}
