export { AccountingProvider, FiscalYearSelect, useAccounting } from "./context";
export { FiscalYearsPage } from "./pages/FiscalYearsPage";
export { ChartOfAccountsPage } from "./pages/ChartOfAccountsPage";
export { JournalPage } from "./pages/JournalPage";
export { JournalEntryPage } from "./pages/JournalEntryPage";
export { ReportsPage } from "./pages/ReportsPage";
export { PostingTemplatesPage } from "./pages/PostingTemplatesPage";
export { TemplatePicker } from "./components/TemplatePicker";
export { YearClosingPage } from "./pages/YearClosingPage";
export { useErrorMessage } from "./api";

/** Menu entries the portal shows for this module; labels are keys in `accounting.nav`. */
export const accountingNavigation = [
  { path: "/accounting/journal", key: "journal" },
  { path: "/accounting/chart-of-accounts", key: "chart" },
  { path: "/accounting/posting-templates", key: "templates" },
  { path: "/accounting/reports", key: "reports" },
  { path: "/accounting/fiscal-years", key: "fiscalYears" },
  { path: "/accounting/year-closing", key: "closing" },
] as const;
