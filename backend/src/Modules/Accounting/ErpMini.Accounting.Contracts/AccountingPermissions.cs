using ErpMini.SharedKernel;

namespace ErpMini.Accounting.Contracts;

[PermissionSet("accounting")]
public static class AccountingPermissions
{
    public const string View = "accounting.view";
    public const string ManageFiscalYears = "accounting.fiscal_year.manage";
    public const string ManageChart = "accounting.chart.manage";
    public const string ManageTemplates = "accounting.template.manage";
    public const string EditJournal = "accounting.journal.edit";
    public const string PostJournal = "accounting.journal.post";
    public const string LockPeriods = "accounting.period.lock";
    public const string CloseYear = "accounting.year.close";
}
