using ErpMini.Accounting.Domain.Accounts;
using ErpMini.Accounting.Domain.Templates;
using ErpMini.SharedKernel;
using Shouldly;
using static ErpMini.Accounting.Domain.Templates.EntrySide;
using static ErpMini.Accounting.Domain.Templates.TemplateAmount;

namespace ErpMini.Accounting.Domain.Tests;

public class PostingTemplateTests
{
    private static readonly Guid Company = Guid.NewGuid();
    private static readonly LocalizedText Names = new() { ["sk"] = "Test" };

    private static PostingTemplateLineInput Line(string account, EntrySide side, TemplateAmount amount) => new(account, side, amount, null);

    private static PostingTemplate Purchase(decimal? vatRate = 23) => PostingTemplate.Create(
        Company, "DF-MAT", Names, TemplateAgenda.PurchaseInvoice, "DF", null, vatRate,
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
        var applied = Purchase().Apply(1230, amountIncludesVat: true);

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
        var applied = Purchase().Apply(1000, amountIncludesVat: false, vatRate: 0);

        applied.VatRate.ShouldBe(0);
        applied.Lines.Select(l => l.AccountNumber).ShouldBe(["112", "321"]);
        applied.Total.ShouldBe(1000);
    }

    [Fact]
    public void Apply_leaves_manual_lines_empty()
    {
        var template = PostingTemplate.Create(Company, "ID-X", Names, TemplateAgenda.General, null, null, null,
            [Line("521", Debit, Total), Line("331", Credit, Manual), Line("336", Credit, Manual)]);

        var applied = template.Apply(500, amountIncludesVat: true);

        applied.Lines.Select(l => l.Amount).ShouldBe([500m, null, null]);
    }

    [Fact]
    public void Template_must_balance_for_every_amount()
    {
        ErrorCode(() => PostingTemplate.Create(Company, "BAD", Names, TemplateAgenda.PurchaseInvoice, null, null, 23,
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
        ErrorCode(() => Purchase(vatRate: null)).ShouldBe("accounting.template.vat_without_rate");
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
        template.Update(template.Code, Names, template.Agenda, template.DocumentType, null, template.VatRate, isActive: false,
            template.Lines.Select(l => new PostingTemplateLineInput(l.AccountNumber, l.Side, l.Amount, l.Text)));

        ErrorCode(() => template.Apply(100, true)).ShouldBe("accounting.template.inactive");
    }

    [Fact]
    public void Apply_rejects_zero_and_sub_cent_amounts()
    {
        ErrorCode(() => Purchase().Apply(0, true)).ShouldBe("accounting.template.zero_amount");
        ErrorCode(() => Purchase().Apply(1.005m, true)).ShouldBe("accounting.entry.invalid_amount");
    }

    [Fact]
    public void Standard_templates_are_valid_and_unique()
    {
        var templates = StandardPostingTemplates.All.Select(d => StandardPostingTemplates.Create(Company, d)).ToList();

        templates.Select(t => t.Code).ShouldBeUnique();
        foreach (var template in templates)
        {
            var applied = template.Apply(1234.56m, amountIncludesVat: true);
            applied.Lines.Where(l => l.Side == Debit).Sum(l => l.Amount)
                .ShouldBe(applied.Lines.Where(l => l.Side == Credit).Sum(l => l.Amount), template.Code);
        }
    }
}
