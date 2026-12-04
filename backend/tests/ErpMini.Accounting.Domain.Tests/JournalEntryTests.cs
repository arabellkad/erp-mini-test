using ErpMini.Accounting.Domain;
using ErpMini.Accounting.Domain.Journal;
using ErpMini.SharedKernel;
using Shouldly;

namespace ErpMini.Accounting.Domain.Tests;

public class JournalEntryTests
{
    private static readonly Guid Company = Guid.NewGuid();
    private static readonly Guid Year = Guid.NewGuid();
    private static readonly Guid User = Guid.NewGuid();
    private static readonly DateOnly Date = new(2026, 3, 10);

    private static JournalLineInput Line(string account, decimal debit, decimal credit) =>
        new(Guid.NewGuid(), account, debit, credit, null);

    private static JournalEntry Draft(params JournalLineInput[] lines) =>
        JournalEntry.CreateDraft(Company, Year, "ID", Date, Date, "Test", lines, null, User, DateTimeOffset.UtcNow);

    [Fact]
    public void Posting_a_balanced_entry_assigns_the_number()
    {
        var entry = Draft(Line("311", 1200, 0), Line("602", 0, 1000), Line("343", 0, 200));

        entry.Post("OF2600001", User, DateTimeOffset.UtcNow);

        entry.Status.ShouldBe(EntryStatus.Posted);
        entry.Number.ShouldBe("OF2600001");
        entry.TotalDebit.ShouldBe(1200);
        entry.TotalCredit.ShouldBe(1200);
    }

    [Fact]
    public void Unbalanced_entry_cannot_be_posted()
    {
        var entry = Draft(Line("518", 300, 0), Line("321", 0, 299));

        var ex = Should.Throw<DomainException>(() => entry.Post("ID1", User, DateTimeOffset.UtcNow));

        ex.Error.ShouldBe(AccountingErrors.Entry.Unbalanced);
        entry.Status.ShouldBe(EntryStatus.Draft);
    }

    [Fact]
    public void Entry_needs_two_lines()
    {
        var entry = Draft(Line("518", 300, 0));

        Should.Throw<DomainException>(() => entry.Post("ID1", User, DateTimeOffset.UtcNow))
            .Error.ShouldBe(AccountingErrors.Entry.TooFewLines);
    }

    [Theory]
    [InlineData(100, 100)]
    [InlineData(0, 0)]
    public void Line_must_have_exactly_one_side(decimal debit, decimal credit)
    {
        Should.Throw<DomainException>(() => Draft(Line("518", debit, credit), Line("321", 0, 100)))
            .Error.ShouldBe(AccountingErrors.Entry.InvalidLine);
    }

    [Fact]
    public void Amounts_have_at_most_two_decimals()
    {
        Should.Throw<DomainException>(() => Draft(Line("518", 10.005m, 0), Line("321", 0, 10.005m)))
            .Error.ShouldBe(AccountingErrors.Entry.InvalidAmount);
    }

    [Fact]
    public void Posted_entry_is_immutable()
    {
        var entry = Draft(Line("518", 300, 0), Line("321", 0, 300));
        entry.Post("ID1", User, DateTimeOffset.UtcNow);

        Should.Throw<DomainException>(() => entry.UpdateDraft("ID", Date, Date, "x", [], null))
            .Error.ShouldBe(AccountingErrors.Entry.NotDraft);
        Should.Throw<DomainException>(entry.EnsureDeletable).Error.ShouldBe(AccountingErrors.Entry.NotDraft);
    }

    [Fact]
    public void Reversal_is_a_red_storno_of_the_same_lines()
    {
        var entry = Draft(Line("518", 300, 0), Line("321", 0, 300));
        entry.Post("DF1", User, DateTimeOffset.UtcNow);

        var reversal = entry.CreateReversal(Date, "Storno DF1", User, DateTimeOffset.UtcNow);
        reversal.Post("DF2", User, DateTimeOffset.UtcNow);

        reversal.Kind.ShouldBe(EntryKind.Reversal);
        reversal.ReversalOfId.ShouldBe(entry.Id);
        entry.ReversedById.ShouldBe(reversal.Id);
        reversal.Lines.Select(l => (l.AccountNumber, l.Debit, l.Credit))
            .ShouldBe([("518", -300m, 0m), ("321", 0m, -300m)]);
    }

    [Fact]
    public void Entry_can_be_reversed_only_once()
    {
        var entry = Draft(Line("518", 300, 0), Line("321", 0, 300));
        entry.Post("DF1", User, DateTimeOffset.UtcNow);
        entry.CreateReversal(Date, "Storno", User, DateTimeOffset.UtcNow);

        Should.Throw<DomainException>(() => entry.CreateReversal(Date, "Again", User, DateTimeOffset.UtcNow))
            .Error.ShouldBe(AccountingErrors.Entry.NotReversible);
    }

    [Fact]
    public void Draft_cannot_be_reversed()
    {
        var entry = Draft(Line("518", 300, 0), Line("321", 0, 300));

        Should.Throw<DomainException>(() => entry.CreateReversal(Date, "Storno", User, DateTimeOffset.UtcNow))
            .Error.ShouldBe(AccountingErrors.Entry.NotReversible);
    }
}
