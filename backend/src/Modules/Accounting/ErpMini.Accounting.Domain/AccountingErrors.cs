using ErpMini.SharedKernel;

namespace ErpMini.Accounting.Domain;

/// <summary>Stable error codes of the accounting module. The frontend translates them.</summary>
public static class AccountingErrors
{
    public static class FiscalYear
    {
        public static readonly Error NotFound = Errors.NotFound("accounting.fiscal_year");
        public static readonly Error InvalidRange = new("accounting.fiscal_year.invalid_range",
            "A fiscal year must start on the first day of a month, end on the last day of a month and last 1 to 15 months.");
        public static readonly Error Overlaps = new("accounting.fiscal_year.overlaps",
            "The fiscal year overlaps an existing fiscal year.", ErrorKind.Conflict);
        public static readonly Error Closed = new("accounting.fiscal_year.closed",
            "The fiscal year is closed.", ErrorKind.Conflict);
        public static readonly Error NotClosed = new("accounting.fiscal_year.not_closed",
            "The fiscal year is not closed.", ErrorKind.Conflict);
        public static readonly Error PreviousNotClosed = new("accounting.fiscal_year.previous_not_closed",
            "The previous fiscal year must be closed first.", ErrorKind.Conflict);
        public static readonly Error NextClosed = new("accounting.fiscal_year.next_closed",
            "The following fiscal year is already closed; reopen it first.", ErrorKind.Conflict);
        public static readonly Error HasDraftEntries = new("accounting.fiscal_year.has_drafts",
            "The fiscal year still has draft entries. Post or delete them before closing.", ErrorKind.Conflict);
        public static readonly Error NoChart = new("accounting.fiscal_year.no_chart",
            "Choose how to create the chart of accounts: from the template or copied from another fiscal year.");
    }

    public static class Period
    {
        public static readonly Error NotFound = Errors.NotFound("accounting.period");
        public static readonly Error Locked = new("accounting.period.locked",
            "The accounting period is locked.", ErrorKind.Conflict);
        public static readonly Error DateOutsideYear = new("accounting.period.date_outside_year",
            "The accounting date is outside the fiscal year.");
    }

    public static class Account
    {
        public static readonly Error NotFound = Errors.NotFound("accounting.account");
        public static readonly Error InvalidNumber = new("accounting.account.invalid_number",
            "An analytic account number is the 3-digit synthetic account followed by 1 to 6 digits.");
        public static readonly Error DuplicateNumber = new("accounting.account.duplicate_number",
            "An account with this number already exists in the fiscal year.", ErrorKind.Conflict);
        public static readonly Error Inactive = new("accounting.account.inactive",
            "The account is inactive.");
        public static readonly Error NotPostable = new("accounting.account.not_postable",
            "Post to an analytic account: this synthetic account has analytic accounts.");
        public static readonly Error SyntheticImmutable = new("accounting.account.synthetic_immutable",
            "Synthetic accounts come from the chart of accounts; only their names and activity can change.");
        public static readonly Error InUse = new("accounting.account.in_use",
            "The account has postings and cannot be deleted. Deactivate it instead.", ErrorKind.Conflict);
        public static readonly Error ClassNotAllowed = new("accounting.account.class_not_allowed",
            "Accounts of this class cannot be created: the app supports the financial accounting classes of the country's chart.");
        public static readonly Error SyntheticNotInChart = new("accounting.account.synthetic_not_in_chart",
            "Only synthetic accounts of the official chart of accounts can be added; create an analytic account instead.");
        public static readonly Error GroupNotInChart = new("accounting.account.group_not_in_chart",
            "A new synthetic account must belong to a group (first two digits) of the official chart of accounts.");
        public static readonly Error ClosingAccountMissing = new("accounting.account.closing_account_missing",
            "Accounts 701, 702, 710 and 431 are required to close the fiscal year.");
    }

    public static class Entry
    {
        public static readonly Error NotFound = Errors.NotFound("accounting.entry");
        public static readonly Error NotDraft = new("accounting.entry.not_draft",
            "Only draft entries can be changed or deleted.", ErrorKind.Conflict);
        public static readonly Error TooFewLines = new("accounting.entry.too_few_lines",
            "An entry needs at least two lines.");
        public static readonly Error Unbalanced = new("accounting.entry.unbalanced",
            "Debit (MD) and credit (D) totals must be equal.");
        public static readonly Error ZeroTotal = new("accounting.entry.zero_total",
            "The entry total must not be zero.");
        public static readonly Error InvalidLine = new("accounting.entry.invalid_line",
            "Each line must have an amount on exactly one side (MD or D).");
        public static readonly Error InvalidAmount = new("accounting.entry.invalid_amount",
            "Amounts can have at most two decimal places.");
        public static readonly Error NotReversible = new("accounting.entry.not_reversible",
            "Only posted regular entries that are not yet reversed can be reversed.", ErrorKind.Conflict);
        public static readonly Error SystemEntry = new("accounting.entry.system",
            "Closing and opening entries are managed by year closing.", ErrorKind.Conflict);
    }

    public static class Template
    {
        public static readonly Error NotFound = Errors.NotFound("accounting.template");
        public static readonly Error InvalidCode = new("accounting.template.invalid_code",
            "A template code has 1 to 15 letters, digits, dots, hyphens or underscores.");
        public static readonly Error DuplicateCode = new("accounting.template.duplicate_code",
            "A posting template with this code already exists.", ErrorKind.Conflict);
        public static readonly Error TooFewLines = new("accounting.template.too_few_lines",
            "A posting template needs at least one debit (MD) and one credit (D) line, and at most 50 lines.");
        public static readonly Error Unbalanced = new("accounting.template.unbalanced",
            "The template does not balance: both sides must take the same amounts (total = base + VAT).");
        public static readonly Error VatWithoutRate = new("accounting.template.vat_without_rate",
            "Lines with the base or VAT amount need a VAT rate on the template.");
        public static readonly Error InvalidVatRate = new("accounting.template.invalid_vat_rate",
            "The VAT rate is a percentage from 0 to 100 with at most two decimal places; a custom rate kind needs one.");
        public static readonly Error Inactive = new("accounting.template.inactive",
            "The posting template is inactive.");
        public static readonly Error ZeroAmount = new("accounting.template.zero_amount",
            "Enter a non-zero amount.");
        public static readonly Error InvalidAgenda = new("accounting.template.invalid_agenda",
            "Unknown agenda, side, amount kind or VAT rate kind.");
        public static readonly Error VatRateNotFound = new("accounting.template.vat_rate_not_found",
            "The country has no VAT rate of this kind on the entry's date.");
        public static readonly Error ReverseChargeWithoutVat = new("accounting.template.reverse_charge_without_vat",
            "Reverse charge needs a VAT rate.");
    }

    public static class NumberSeries
    {
        public static readonly Error NotFound = new("accounting.number_series.not_found",
            "No number series exists for this document type in the fiscal year.", ErrorKind.NotFound);
        public static readonly Error Duplicate = new("accounting.number_series.duplicate",
            "A number series for this document type already exists in the fiscal year.", ErrorKind.Conflict);
        public static readonly Error InvalidCode = new("accounting.number_series.invalid_code",
            "Document type codes have 1 to 10 upper-case letters or digits.");
        public static readonly Error InvalidPrefix = new("accounting.number_series.invalid_prefix",
            "The prefix is required and has at most 20 characters without spaces.");
        public static readonly Error NumberAlreadyUsed = new("accounting.number_series.number_already_used",
            "The next number must be higher than the last number already used; documents cannot be numbered into a gap.",
            ErrorKind.Conflict);
        public static readonly Error FormatLocked = new("accounting.number_series.format_locked",
            "The prefix and padding cannot change once the series has numbered a document.", ErrorKind.Conflict);
        public static readonly Error PrefixInUse = new("accounting.number_series.prefix_in_use",
            "Another number series of the fiscal year already uses this prefix.", ErrorKind.Conflict);
        public static readonly Error PrefixOverlaps = new("accounting.number_series.prefix_overlaps",
            "The prefix overlaps another series' prefix: one is the other followed by digits, so their numbers could coincide.",
            ErrorKind.Conflict);
    }
}
