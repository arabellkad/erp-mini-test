using ErpMini.Accounting.Contracts;
using ErpMini.Accounting.Domain.Journal;
using FluentValidation;

namespace ErpMini.Accounting.Application.Validation;

public sealed class CreateFiscalYearRequestValidator : AbstractValidator<CreateFiscalYearRequest>
{
    public CreateFiscalYearRequestValidator()
    {
        RuleFor(x => x.EndDate).GreaterThan(x => x.StartDate);
        RuleFor(x => x.Code).MaximumLength(20);
    }
}

public sealed class CreateAccountRequestValidator : AbstractValidator<CreateAccountRequest>
{
    public CreateAccountRequestValidator()
    {
        RuleFor(x => x.Number).NotEmpty().Matches(@"^\d{3,9}$").WithErrorCode("accounting.account.invalid_number");
        RuleFor(x => x.Names).NotEmpty().Must(n => n.Values.Any(v => !string.IsNullOrWhiteSpace(v)))
            .WithErrorCode("accounting.account.name_required");
        RuleForEach(x => x.Names).Must(kv => kv.Key.Length is >= 2 and <= 5 && kv.Value.Length <= 200);
    }
}

public sealed class UpdateAccountRequestValidator : AbstractValidator<UpdateAccountRequest>
{
    public UpdateAccountRequestValidator()
    {
        RuleFor(x => x.Names).NotEmpty().Must(n => n.Values.Any(v => !string.IsNullOrWhiteSpace(v)))
            .WithErrorCode("accounting.account.name_required");
        RuleForEach(x => x.Names).Must(kv => kv.Key.Length is >= 2 and <= 5 && kv.Value.Length <= 200);
    }
}

public sealed class CreateNumberSeriesRequestValidator : AbstractValidator<CreateNumberSeriesRequest>
{
    public CreateNumberSeriesRequestValidator()
    {
        RuleFor(x => x.DocumentType).NotEmpty().Matches("^[A-Z0-9]{1,10}$").WithErrorCode("accounting.number_series.invalid_code");
        RuleFor(x => x.Names).NotEmpty();
        // Null means the default prefix (document type + year); an explicit prefix must be valid.
        RuleFor(x => x.Prefix).Must(NumberSeries.IsValidPrefix).When(x => x.Prefix is not null)
            .WithErrorCode("accounting.number_series.invalid_prefix");
        RuleFor(x => x.Padding).InclusiveBetween(1, 10).When(x => x.Padding is not null);
    }
}

public sealed class UpdateNumberSeriesRequestValidator : AbstractValidator<UpdateNumberSeriesRequest>
{
    public UpdateNumberSeriesRequestValidator()
    {
        RuleFor(x => x.Names).NotEmpty();
        RuleFor(x => x.Prefix).Must(NumberSeries.IsValidPrefix).WithErrorCode("accounting.number_series.invalid_prefix");
        RuleFor(x => x.NextNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.Padding).InclusiveBetween(1, 10);
    }
}

public sealed class JournalEntryRequestValidator : AbstractValidator<JournalEntryRequest>
{
    public JournalEntryRequestValidator()
    {
        RuleFor(x => x.DocumentType).NotEmpty().MaximumLength(10);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(500);
        RuleFor(x => x.ExternalReference).MaximumLength(200);
        RuleFor(x => x.Lines).NotNull().Must(l => l.Count <= 1000);
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.AccountNumber).NotEmpty().Matches(@"^\d{3,9}$").WithErrorCode("accounting.account.invalid_number");
            line.RuleFor(l => l.Text).MaximumLength(500);
            line.RuleFor(l => l.Debit).InclusiveBetween(-999_999_999_999m, 999_999_999_999m);
            line.RuleFor(l => l.Credit).InclusiveBetween(-999_999_999_999m, 999_999_999_999m);
        });
    }
}

public sealed class PostingTemplateRequestValidator : AbstractValidator<PostingTemplateRequest>
{
    private static readonly string[] Agendas = ["general", "purchaseInvoice", "salesInvoice", "bank", "cash"];
    private static readonly string[] Sides = ["debit", "credit"];
    private static readonly string[] Amounts = ["total", "base", "vat", "manual"];
    private static readonly string[] VatKinds = ["standard", "reduced", "secondReduced", "zero", "custom"];

    public PostingTemplateRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().Matches(@"^\s*[A-Za-z0-9._\-]{1,15}\s*$").WithErrorCode("accounting.template.invalid_code");
        RuleFor(x => x.Names).NotEmpty().Must(n => n.Values.Any(v => !string.IsNullOrWhiteSpace(v)))
            .WithErrorCode("accounting.template.name_required");
        RuleForEach(x => x.Names).Must(kv => kv.Key.Length is >= 2 and <= 5 && kv.Value.Length <= 200);
        RuleFor(x => x.Agenda).Must(a => Agendas.Contains(a, StringComparer.OrdinalIgnoreCase))
            .WithErrorCode("accounting.template.invalid_agenda");
        RuleFor(x => x.DocumentType).MaximumLength(10);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.VatKind).Must(k => VatKinds.Contains(k, StringComparer.OrdinalIgnoreCase))
            .When(x => !string.IsNullOrEmpty(x.VatKind))
            .WithErrorCode("accounting.template.invalid_vat_rate");
        RuleFor(x => x.VatRate).Must(r => r is >= 0 and <= 100 && decimal.Round(r.Value, 2) == r)
            .When(x => string.Equals(x.VatKind, "custom", StringComparison.OrdinalIgnoreCase))
            .WithErrorCode("accounting.template.invalid_vat_rate");
        RuleFor(x => x.ReverseCharge).Equal(false).When(x => string.IsNullOrEmpty(x.VatKind))
            .WithErrorCode("accounting.template.reverse_charge_without_vat");
        RuleFor(x => x.Lines).NotNull();
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.AccountNumber).NotEmpty().Matches(@"^\d{3,9}$").WithErrorCode("accounting.account.invalid_number");
            line.RuleFor(l => l.Side).Must(s => Sides.Contains(s, StringComparer.OrdinalIgnoreCase))
                .WithErrorCode("accounting.template.invalid_agenda");
            line.RuleFor(l => l.Amount).Must(a => Amounts.Contains(a, StringComparer.OrdinalIgnoreCase))
                .WithErrorCode("accounting.template.invalid_agenda");
            line.RuleFor(l => l.Text).MaximumLength(500);
        });
    }
}

public sealed class ApplyPostingTemplateRequestValidator : AbstractValidator<ApplyPostingTemplateRequest>
{
    public ApplyPostingTemplateRequestValidator()
    {
        RuleFor(x => x.Amount).NotEqual(0).WithErrorCode("accounting.template.zero_amount")
            .InclusiveBetween(-999_999_999_999m, 999_999_999_999m);
        RuleFor(x => x.VatRate).InclusiveBetween(0, 100).When(x => x.VatRate is not null)
            .WithErrorCode("accounting.template.invalid_vat_rate");
    }
}

public sealed class ReverseEntryRequestValidator : AbstractValidator<ReverseEntryRequest>
{
    public ReverseEntryRequestValidator()
    {
        RuleFor(x => x.Description).MaximumLength(500);
    }
}
