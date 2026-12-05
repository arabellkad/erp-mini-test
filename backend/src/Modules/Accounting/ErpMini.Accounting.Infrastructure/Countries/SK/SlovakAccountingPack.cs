using ErpMini.Accounting.Application.Abstractions;
using ErpMini.Accounting.Domain.Accounts;
using ErpMini.Accounting.Domain.Closing;
using ErpMini.Accounting.Domain.Journal;
using ErpMini.Accounting.Domain.Templates;
using ErpMini.Accounting.Domain.Tax;
using static ErpMini.Accounting.Domain.Templates.EntrySide;
using static ErpMini.Accounting.Domain.Templates.TemplateAmount;

namespace ErpMini.Accounting.Infrastructure.Countries.SK;

/// <summary>
/// Slovakia: účtová osnova for podnikatelia (Opatrenie MF SR č. MF/23377/2002-92), year closing via
/// 701/702/710 with the result in 431, fiscal years of up to 15 months (zákon č. 431/2002 Z. z.),
/// and VAT rates under zákon č. 222/2004 Z. z.
/// </summary>
public sealed class SlovakAccountingPack : IAccountingCountryPack
{
    private static readonly Lazy<IReadOnlyList<ChartTemplateAccount>> Chart = new(() => EmbeddedChart.Load("SK"));

    public string Country => "SK";

    public IReadOnlyList<ChartTemplateAccount> ChartOfAccounts => Chart.Value;

    /// <summary>
    /// Classes 0–7 (financial accounting); 8 and 9 are for vnútroorganizačné účtovníctvo, not supported.
    /// The rámcová účtová osnova is taken as binding down to synthetic accounts; companies add analytic
    /// accounts. <i>To be confirmed by a Slovak accountant</i> whether own synthetic accounts within a
    /// group are allowed; if so, switch to <see cref="SyntheticAccountPolicy.WithinChartGroups"/>.
    /// </summary>
    public ChartRules ChartRules { get; } = new(new HashSet<int> { 0, 1, 2, 3, 4, 5, 6, 7 }, SyntheticAccountPolicy.ChartOnly);

    public ClosingAccounts ClosingAccounts { get; } = new(
        OpeningBalance: "701", ClosingBalance: "702", ProfitAndLoss: "710", ResultPendingApproval: "431");

    public int MaxFiscalYearMonths => 15;

    public IReadOnlyList<NumberSeriesDefinition> NumberSeries { get; } =
    [
        Series("ID", "Interný doklad", "Internal document"),
        Series("BV", "Bankový výpis", "Bank statement"),
        Series("PD", "Pokladničný doklad", "Cash voucher"),
        Series("OF", "Odoslaná faktúra", "Issued invoice"),
        Series("DF", "Došlá faktúra", "Received invoice"),
        Series(Domain.Journal.NumberSeries.ClosingDocumentType, "Uzávierka", "Year closing"),
        Series(Domain.Journal.NumberSeries.OpeningDocumentType, "Otvorenie účtov", "Opening of accounts"),
    ];

    /// <summary>
    /// Rates since the 2025 consolidation package (zákon č. 278/2024 Z. z.): 23 % standard, 19 % and 5 %
    /// reduced. Before 2025: 20 % standard and 10 % reduced; 5 % applies from 2023.
    /// </summary>
    public VatRateTable VatRates { get; } = new(
    [
        new(VatRateKind.Standard, 20m, ValidTo: new DateOnly(2024, 12, 31)),
        new(VatRateKind.Standard, 23m, ValidFrom: new DateOnly(2025, 1, 1)),
        new(VatRateKind.Reduced, 10m, ValidTo: new DateOnly(2024, 12, 31)),
        new(VatRateKind.Reduced, 19m, ValidFrom: new DateOnly(2025, 1, 1)),
        new(VatRateKind.SecondReduced, 5m, ValidFrom: new DateOnly(2023, 1, 1)),
        new(VatRateKind.Zero, 0m),
    ]);

    /// <summary>
    /// Standard predkontácie for a VAT payer. A company gets them with its first fiscal year and can
    /// edit, deactivate or delete them like its own templates. All accounts are synthetic accounts of
    /// the účtová osnova (211 Pokladnica, 221 Bankové účty, 321 Dodávatelia, 311 Odberatelia, 343 DPH).
    /// </summary>
    public IReadOnlyList<StandardPostingTemplate> PostingTemplates { get; } =
    [
        // Záväzky – došlé faktúry
        Purchase("DF-MAT", "Nákup materiálu na sklad", "Material purchase (to stock)", "112"),
        Purchase("DF-SPM", "Nákup spotrebného materiálu", "Consumables purchase", "501"),
        Purchase("DF-TOV", "Nákup tovaru na sklad", "Goods purchase (to stock)", "132"),
        Purchase("DF-SLU", "Nákup služieb", "Services purchase", "518"),
        Purchase("DF-ENE", "Energie", "Energy", "502"),
        Purchase("DF-OPR", "Opravy a udržiavanie", "Repairs and maintenance", "511"),
        Purchase("DF-DHM", "Obstaranie dlhodobého hmotného majetku", "Acquisition of fixed assets", "042"),
        Template("DF-PDP", "Služby z EÚ – prenesenie daňovej povinnosti", "EU services – reverse charge",
            TemplateAgenda.PurchaseInvoice, "DF", new TemplateVat(VatRateKind.Standard, ReverseCharge: true),
            Line("518", Debit, Base), Line("343", Debit, Vat), Line("321", Credit, Total), Line("343", Credit, Vat)),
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
        Template("PD-NAK", "Nákup v hotovosti", "Cash purchase", TemplateAgenda.Cash, "PD", StandardVat,
            Line("501", Debit, Base), Line("343", Debit, Vat), Line("211", Credit, Total)),
        Template("PD-TRZ", "Tržba v hotovosti", "Cash sale", TemplateAgenda.Cash, "PD", StandardVat,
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

    private static readonly TemplateVat StandardVat = new(VatRateKind.Standard);

    private static NumberSeriesDefinition Series(string type, string sk, string en) =>
        new(type, new LocalizedText { ["sk"] = sk, ["en"] = en });

    /// <summary>Došlá faktúra: expense or asset + input VAT against 321 Dodávatelia.</summary>
    private static StandardPostingTemplate Purchase(string code, string sk, string en, string account) =>
        Template(code, sk, en, TemplateAgenda.PurchaseInvoice, "DF", StandardVat,
            Line(account, Debit, Base), Line("343", Debit, Vat), Line("321", Credit, Total));

    /// <summary>Odoslaná faktúra: 311 Odberatelia against revenue + output VAT.</summary>
    private static StandardPostingTemplate Sale(string code, string sk, string en, string account) =>
        Template(code, sk, en, TemplateAgenda.SalesInvoice, "OF", StandardVat,
            Line("311", Debit, Total), Line(account, Credit, Base), Line("343", Credit, Vat));

    /// <summary>Bank movement: <paramref name="account"/> on <paramref name="side"/>, 221 Bankové účty on the other.</summary>
    private static StandardPostingTemplate Bank(string code, string sk, string en, string account, EntrySide side) =>
        Template(code, sk, en, TemplateAgenda.Bank, "BV", null,
            side == Debit ? Line(account, Debit, Total) : Line("221", Debit, Total),
            side == Debit ? Line("221", Credit, Total) : Line(account, Credit, Total));

    private static StandardPostingTemplate Template(
        string code, string sk, string en, TemplateAgenda agenda, string documentType, TemplateVat? vat,
        params PostingTemplateLineInput[] lines) =>
        new(code, new LocalizedText { ["sk"] = sk, ["en"] = en }, agenda, documentType, vat, lines);

    private static PostingTemplateLineInput Line(string account, EntrySide side, TemplateAmount amount) =>
        new(account, side, amount, null);
}
