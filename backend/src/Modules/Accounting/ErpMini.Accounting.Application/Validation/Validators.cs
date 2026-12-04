using ErpMini.Accounting.Contracts;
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
        RuleFor(x => x.Prefix).MaximumLength(20);
        RuleFor(x => x.Padding).InclusiveBetween(1, 10).When(x => x.Padding is not null);
    }
}

public sealed class UpdateNumberSeriesRequestValidator : AbstractValidator<UpdateNumberSeriesRequest>
{
    public UpdateNumberSeriesRequestValidator()
    {
        RuleFor(x => x.Names).NotEmpty();
        RuleFor(x => x.Prefix).MaximumLength(20);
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

public sealed class ReverseEntryRequestValidator : AbstractValidator<ReverseEntryRequest>
{
    public ReverseEntryRequestValidator()
    {
        RuleFor(x => x.Description).MaximumLength(500);
    }
}
