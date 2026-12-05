using ErpMini.Accounting.Domain.Accounts;
using ErpMini.Accounting.Domain.Templates;
using ErpMini.Accounting.Domain.Tax;
using ErpMini.SharedKernel;
using Shouldly;
using static ErpMini.Accounting.Domain.Templates.EntrySide;
using static ErpMini.Accounting.Domain.Templates.TemplateAmount;

namespace ErpMini.Accounting.Domain.Tests;

public class PostingTemplateTests
{
    private static readonly Guid Company = Guid.NewGuid();
    private static readonly LocalizedText Names = new() { ["sk"] = "Test" };

    private static readonly DateOnly Date2025 = new(2025, 6, 1);

    private static readonly VatRateTable Rates = new(
    [
        new(VatRateKind.Standard, 20m, ValidTo: new DateOnly(2024, 12, 31)),
        new(VatRateKind.Standard, 23m, ValidFrom: new DateOnly(2025, 1, 1)),
        new(VatRateKind.Reduced, 19m, ValidFrom: new DateOnly(2025, 1, 1)),
        new(VatRateKind.Zero, 0m),
    ]);

    private static readonly TemplateVat Standard = new(VatRateKind.Standard);

    private static PostingTemplateLineInput Line(string account, EntrySide side, TemplateAmount amount) => new(account, side, amount, null);

    private static PostingTemplate Purchase(TemplateVat? vat = null, bool noVat = false) => PostingTemplate.Create(
        Company, "DF-MAT", Names, TemplateAgenda.PurchaseInvoice, "DF", null, noVat ? null : vat ?? Standard,
        [Line("112", Debit, Base), Line("343", Debit, Vat), Line("321", Credit, Total)]);

    private static string ErrorCode(Action action) => Should.Throw<DomainException>(action).Error.Code;

    [Theory]
    [InlineData(1230, true, 1000, 230, 1230)]
    [InlineData(1000, false, 1000, 230, 1230)]
    [InlineData(100, true, 81.30, 18.70, 100)]      // 18.699… rounds up
    [InlineData(0.05, false, 0.05, 0.01, 0.06)]     // 0.0115 rounds to 0.01
    [InlineData(-1230, true, -1000, -230, -1230)]   // dobropis
    public void SplitVat_rounds_vat_to_cents(decimal amount, bool includesVat, decimal vatBase, decimal vat, decimal total)
    {
        PostingTemplate.SplitVat(amount, includesVat, 23).ShouldBe((vatBase, vat, total));
    }

    [Fact]
    public void Apply_splits_the_total_into_base_and_vat_lines()
    {
        var applied = Purchase().Apply(1230, amountIncludesVat: true, Rates, Date2025);

        applied.Lines.Select(l => (l.AccountNumber, l.Side, l.Amount)).ShouldBe(
        [
            ("112", Debit, (decimal?)1000),
            ("343", Debit, 230),
            ("321", Credit, 1230),
        ]);
        applied.Lines.Where(l => l.Side == Debit).Sum(l => l.Amount).ShouldBe(applied.Lines.Where(l => l.Side == Credit).Sum(l => l.Amount));
    }

    [Fact]
    public void Apply_uses_an_overridden_rate_and_drops_zero_vat_lines()
    {
        var applied = Purchase().Apply(1000, amountIncludesVat: false, Rates, Date2025, rateOverride: 0);

        applied.VatRate.ShouldBe(0);
        applied.Lines.Select(l => l.AccountNumber).ShouldBe(["112", "321"]);
        applied.Total.ShouldBe(1000);
    }

    [Fact]
    public void Apply_leaves_manual_lines_empty()
    {
        var template = PostingTemplate.Create(Company, "ID-X", Names, TemplateAgenda.General, null, null, null,
            [Line("521", Debit, Total), Line("331", Credit, Manual), Line("336", Credit, Manual)]);

        var applied = template.Apply(500, amountIncludesVat: true, Rates, Date2025);

        applied.Lines.Select(l => l.Amount).ShouldBe([500m, null, null]);
    }

    [Fact]
    public void Template_must_balance_for_every_amount()
    {
        ErrorCode(() => PostingTemplate.Create(Company, "BAD", Names, TemplateAgenda.PurchaseInvoice, null, null, Standard,
                [Line("112", Debit, Total), Line("343", Debit, Vat), Line("321", Credit, Total)]))
            .ShouldBe("accounting.template.unbalanced");
    }

    [Fact]
    public void Template_needs_both_sides()
    {
        ErrorCode(() => PostingTemplate.Create(Company, "BAD", Names, TemplateAgenda.General, null, null, null,
                [Line("518", Debit, Manual), Line("511", Debit, Manual)]))
            .ShouldBe("accounting.template.too_few_lines");
    }

    [Fact]
    public void Base_and_vat_lines_need_a_rate()
    {
        ErrorCode(() => Purchase(noVat: true)).ShouldBe("accounting.template.vat_without_rate");
    }

    [Theory]
    [InlineData("")]
    [InlineData("has space")]
    [InlineData("WAY-TOO-LONG-CODE")]
    public void Code_is_validated(string code)
    {
        ErrorCode(() => PostingTemplate.Create(Company, code, Names, TemplateAgenda.General, null, null, null,
                [Line("521", Debit, Total), Line("331", Credit, Total)]))
            .ShouldBe("accounting.template.invalid_code");
    }

    [Fact]
    public void Inactive_template_cannot_be_applied()
    {
        var template = Purchase();
        template.Update(template.Code, Names, template.Agenda, template.DocumentType, null, template.Vat, isActive: false,
            template.Lines.Select(l => new PostingTemplateLineInput(l.AccountNumber, l.Side, l.Amount, l.Text)));

        ErrorCode(() => template.Apply(100, true, Rates, Date2025)).ShouldBe("accounting.template.inactive");
    }

    [Fact]
    public void Apply_rejects_zero_and_sub_cent_amounts()
    {
        ErrorCode(() => Purchase().Apply(0, true, Rates, Date2025)).ShouldBe("accounting.template.zero_amount");
        ErrorCode(() => Purchase().Apply(1.005m, true, Rates, Date2025)).ShouldBe("accounting.entry.invalid_amount");
    }

    [Theory]
    [InlineData(2024, 12, 31, 20, 1000, 200)]
    [InlineData(2025, 1, 1, 23, 1000, 230)]
    public void Apply_uses_the_rate_valid_on_the_entry_date(int y, int m, int d, decimal rate, decimal vatBase, decimal vat)
    {
        var applied = Purchase().Apply(vatBase, amountIncludesVat: false, Rates, new DateOnly(y, m, d));

        applied.VatRate.ShouldBe(rate);
        applied.Vat.ShouldBe(vat);
    }

    [Fact]
    public void Apply_fails_when_the_country_has_no_rate_of_the_kind_on_the_date()
    {
        var template = Purchase(new TemplateVat(VatRateKind.Reduced));

        ErrorCode(() => template.Apply(100, true, Rates, new DateOnly(2024, 6, 1))).ShouldBe("accounting.template.vat_rate_not_found");
    }

    [Fact]
    public void Custom_rate_is_used_as_is_and_must_be_valid()
    {
        Purchase(new TemplateVat(VatRateKind.Custom, 7.5m)).Apply(1000, false, Rates, Date2025).Vat.ShouldBe(75);
        ErrorCode(() => Purchase(new TemplateVat(VatRateKind.Custom))).ShouldBe("accounting.template.invalid_vat_rate");
        ErrorCode(() => Purchase(new TemplateVat(VatRateKind.Custom, 100.5m))).ShouldBe("accounting.template.invalid_vat_rate");
    }

    [Fact]
    public void Custom_rate_is_dropped_for_other_kinds()
    {
        var template = Purchase(new TemplateVat(VatRateKind.Standard, 7m));

        template.VatKind.ShouldBe(VatRateKind.Standard);
        template.VatRate.ShouldBeNull();
    }

    private static PostingTemplate ReverseCharge() => PostingTemplate.Create(
        Company, "DF-PDP", Names, TemplateAgenda.PurchaseInvoice, "DF", null, Standard with { ReverseCharge = true },
        [Line("518", Debit, Base), Line("343", Debit, Vat), Line("321", Credit, Total), Line("343", Credit, Vat)]);

    [Fact]
    public void Reverse_charge_pays_the_base_and_self_assesses_vat_on_both_sides()
    {
        // The amount is the base even when "with VAT" is chosen: the supplier invoices without VAT.
        var applied = ReverseCharge().Apply(1000, amountIncludesVat: true, Rates, Date2025);

        applied.Lines.Select(l => (l.AccountNumber, l.Side, l.Amount)).ShouldBe(
        [
            ("518", Debit, (decimal?)1000),
            ("343", Debit, 230),
            ("321", Credit, 1000),
            ("343", Credit, 230),
        ]);
        (applied.Base, applied.Vat, applied.Total).ShouldBe((1000m, 230m, 1000m));
    }

    [Fact]
    public void Reverse_charge_template_must_carry_vat_on_both_sides()
    {
        ErrorCode(() => PostingTemplate.Create(Company, "BAD", Names, TemplateAgenda.PurchaseInvoice, null, null,
                Standard with { ReverseCharge = true },
                [Line("518", Debit, Base), Line("343", Debit, Vat), Line("321", Credit, Total)]))
            .ShouldBe("accounting.template.unbalanced");

        // A normal purchase template is not balanced as a reverse-charge one.
        ErrorCode(() => Purchase(Standard with { ReverseCharge = true })).ShouldBe("accounting.template.unbalanced");
    }
}
