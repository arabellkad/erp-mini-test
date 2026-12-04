"use client";

import { useState } from "react";
import Link from "next/link";
import { useLocale, useTranslations } from "next-intl";
import type { FiscalYear } from "@erp/api-client";
import { formatAmount, formatAmountOrBlank, formatDate } from "@erp/i18n";
import { Alert, Button, DataTable, EmptyState, Input, PageHeader, Select, Spinner, Td, Th, cn } from "@erp/ui";
import { useAccountCard, useAccounts, useErrorMessage, useGeneralLedger, useJournalReport, useTrialBalance } from "../api";
import { FiscalYearSelect, useAccounting } from "../context";

const tabs = ["trialBalance", "generalLedger", "accountCard", "journal"] as const;
type Tab = (typeof tabs)[number];

function csvUrl(path: string, params: Record<string, string | number | boolean | undefined>) {
  const query = new URLSearchParams({ format: "csv" });
  for (const [k, v] of Object.entries(params)) if (v !== undefined && v !== "") query.set(k, String(v));
  return `/api/erp/api/accounting/reports/${path}?${query}`;
}

export function ReportsPage({ initialTab = "trialBalance" }: { initialTab?: Tab }) {
  const t = useTranslations("accounting");
  const { year } = useAccounting();
  const [tab, setTab] = useState<Tab>(initialTab);

  return (
    <>
      <PageHeader title={t("reports.title")} description={t("reports.description")} actions={<FiscalYearSelect />} />
      <div className="mb-6 flex flex-wrap gap-1 border-b border-line" role="tablist">
        {tabs.map((key) => (
          <button key={key} role="tab" aria-selected={tab === key} onClick={() => setTab(key)}
            className={cn("-mb-px border-b-2 px-4 py-2 text-sm font-medium",
              tab === key ? "border-accent text-accent" : "border-transparent text-fg-muted hover:text-fg")}>
            {t(`reports.${key}.title`)}
          </button>
        ))}
      </div>
      {!year ? <EmptyState title={t("fiscalYear.empty")} /> : (
        <>
          {tab === "trialBalance" ? <TrialBalanceReport year={year} /> : null}
          {tab === "generalLedger" ? <GeneralLedgerReport year={year} /> : null}
          {tab === "accountCard" ? <AccountCardReport year={year} /> : null}
          {tab === "journal" ? <JournalReport year={year} /> : null}
        </>
      )}
    </>
  );
}

function PeriodRange({ year, from, to, onChange }: {
  year: FiscalYear; from: number; to: number; onChange: (from: number, to: number) => void;
}) {
  const t = useTranslations("accounting");
  return (
    <>
      <label className="flex items-center gap-2 text-sm">
        <span className="text-fg-muted">{t("reports.fromPeriod")}</span>
        <Select className="w-auto" value={from} onChange={(e) => onChange(Number(e.target.value), Math.max(to, Number(e.target.value)))}>
          {year.periods.map((p) => <option key={p.number} value={p.number}>{p.startDate.slice(0, 7)}</option>)}
        </Select>
      </label>
      <label className="flex items-center gap-2 text-sm">
        <span className="text-fg-muted">{t("reports.toPeriod")}</span>
        <Select className="w-auto" value={to} onChange={(e) => onChange(Math.min(from, Number(e.target.value)), Number(e.target.value))}>
          {year.periods.map((p) => <option key={p.number} value={p.number}>{p.startDate.slice(0, 7)}</option>)}
        </Select>
      </label>
    </>
  );
}

function Toolbar({ children, csv }: { children: React.ReactNode; csv: string }) {
  const tc = useTranslations("common");
  return (
    <div className="mb-4 flex flex-wrap items-center gap-3">
      {children}
      <a href={csv} className="ml-auto"><Button variant="secondary" size="sm" type="button">{tc("exportCsv")}</Button></a>
    </div>
  );
}

function Checkbox({ label, checked, onChange }: { label: string; checked: boolean; onChange: (v: boolean) => void }) {
  return (
    <label className="flex items-center gap-2 text-sm text-fg-muted">
      <input type="checkbox" checked={checked} onChange={(e) => onChange(e.target.checked)} />
      {label}
    </label>
  );
}

function ReportState({ isLoading, error }: { isLoading: boolean; error: unknown }) {
  const tc = useTranslations("common");
  const errorMessage = useErrorMessage();
  if (isLoading) return <Spinner label={tc("loading")} />;
  if (error) return <Alert>{errorMessage(error)}</Alert>;
  return null;
}

function TrialBalanceReport({ year }: { year: FiscalYear }) {
  const t = useTranslations("accounting");
  const tc = useTranslations("common");
  const locale = useLocale();
  const { href } = useAccounting();
  const [q, setQ] = useState({ fromPeriod: 1, toPeriod: year.periods.length, level: "synthetic", includeClosing: false });
  const query = { fiscalYearId: year.id, ...q, toPeriod: Math.min(q.toPeriod, year.periods.length) };
  const { data, isLoading, error } = useTrialBalance(query);
  const a = (v: number) => formatAmountOrBlank(v, locale);

  return (
    <>
      <Toolbar csv={csvUrl("trial-balance", { FiscalYearId: year.id, FromPeriod: query.fromPeriod, ToPeriod: query.toPeriod, Level: q.level, IncludeClosing: q.includeClosing })}>
        <PeriodRange year={year} from={query.fromPeriod} to={query.toPeriod} onChange={(fromPeriod, toPeriod) => setQ({ ...q, fromPeriod, toPeriod })} />
        <Select className="w-auto" value={q.level} onChange={(e) => setQ({ ...q, level: e.target.value })} aria-label={t("reports.level")}>
          <option value="synthetic">{t("reports.synthetic")}</option>
          <option value="analytic">{t("reports.analytic")}</option>
        </Select>
        <Checkbox label={t("reports.includeClosing")} checked={q.includeClosing} onChange={(includeClosing) => setQ({ ...q, includeClosing })} />
      </Toolbar>
      <ReportState isLoading={isLoading} error={error} />
      {data ? (
        data.rows.length === 0 ? <EmptyState title={tc("noData")} /> : (
          <DataTable>
            <thead>
              <tr>
                <Th rowSpan={2}>{t("account.number")}</Th>
                <Th rowSpan={2}>{t("account.name")}</Th>
                <Th colSpan={2} className="text-center">{t("reports.opening")}</Th>
                <Th colSpan={2} className="text-center">{t("reports.turnover")}</Th>
                <Th colSpan={2} className="text-center">{t("reports.closing")}</Th>
              </tr>
              <tr>
                {[0, 1, 2].flatMap((i) => [
                  <Th key={`d${i}`} numeric>{t("entry.debit")}</Th>,
                  <Th key={`c${i}`} numeric>{t("entry.credit")}</Th>,
                ])}
              </tr>
            </thead>
            <tbody>
              {data.rows.map((r) => (
                <tr key={r.accountNumber} className="hover:bg-muted/60">
                  <Td className="font-mono">{r.accountNumber}</Td>
                  <Td>{r.accountName}</Td>
                  <Td numeric>{a(r.openingDebit)}</Td>
                  <Td numeric>{a(r.openingCredit)}</Td>
                  <Td numeric>{a(r.turnoverDebit)}</Td>
                  <Td numeric>{a(r.turnoverCredit)}</Td>
                  <Td numeric>{a(r.closingDebit)}</Td>
                  <Td numeric>{a(r.closingCredit)}</Td>
                </tr>
              ))}
            </tbody>
            <tfoot>
              <tr className="font-semibold">
                <Td colSpan={2}>{tc("total")}</Td>
                {[data.totals.openingDebit, data.totals.openingCredit, data.totals.turnoverDebit, data.totals.turnoverCredit,
                  data.totals.closingDebit, data.totals.closingCredit].map((v, i) => <Td key={i} numeric>{formatAmount(v, locale)}</Td>)}
              </tr>
            </tfoot>
          </DataTable>
        )
      ) : null}
      <p className="mt-3 text-xs text-fg-muted">{t("reports.trialBalance.hint")} <Link className="text-accent hover:underline" href={href("/journal")}>{t("journal.title")}</Link></p>
    </>
  );
}

function GeneralLedgerReport({ year }: { year: FiscalYear }) {
  const t = useTranslations("accounting");
  const tc = useTranslations("common");
  const locale = useLocale();
  const [q, setQ] = useState({ fromPeriod: 1, toPeriod: year.periods.length, includeClosing: false });
  const query = { fiscalYearId: year.id, ...q, toPeriod: Math.min(q.toPeriod, year.periods.length) };
  const { data, isLoading, error } = useGeneralLedger(query);

  return (
    <>
      <Toolbar csv={csvUrl("general-ledger", { fiscalYearId: year.id, fromPeriod: query.fromPeriod, toPeriod: query.toPeriod, includeClosing: q.includeClosing })}>
        <PeriodRange year={year} from={query.fromPeriod} to={query.toPeriod} onChange={(fromPeriod, toPeriod) => setQ({ ...q, fromPeriod, toPeriod })} />
        <Checkbox label={t("reports.includeClosing")} checked={q.includeClosing} onChange={(includeClosing) => setQ({ ...q, includeClosing })} />
      </Toolbar>
      <ReportState isLoading={isLoading} error={error} />
      {data?.accounts.length === 0 ? <EmptyState title={tc("noData")} /> : null}
      <div className="flex flex-col gap-4">
        {data?.accounts.map((acc) => (
          <section key={acc.accountNumber}>
            <h3 className="mb-2 font-semibold"><span className="font-mono">{acc.accountNumber}</span> {acc.accountName}</h3>
            <DataTable>
              <thead>
                <tr>
                  <Th>{t("reports.period")}</Th>
                  <Th numeric>{t("entry.debit")}</Th>
                  <Th numeric>{t("entry.credit")}</Th>
                  <Th numeric>{t("reports.balance")}</Th>
                </tr>
              </thead>
              <tbody>
                <tr className="text-fg-muted">
                  <Td>{t("reports.opening")}</Td><Td /><Td />
                  <Td numeric>{formatAmount(acc.openingBalance, locale)}</Td>
                </tr>
                {acc.periods.map((p) => (
                  <tr key={p.period}>
                    <Td>{year.periods[p.period - 1]?.startDate.slice(0, 7)}</Td>
                    <Td numeric>{formatAmountOrBlank(p.debit, locale)}</Td>
                    <Td numeric>{formatAmountOrBlank(p.credit, locale)}</Td>
                    <Td numeric>{formatAmount(p.balance, locale)}</Td>
                  </tr>
                ))}
              </tbody>
              <tfoot>
                <tr className="font-semibold">
                  <Td>{tc("total")}</Td>
                  <Td numeric>{formatAmount(acc.totalDebit, locale)}</Td>
                  <Td numeric>{formatAmount(acc.totalCredit, locale)}</Td>
                  <Td numeric>{formatAmount(acc.closingBalance, locale)}</Td>
                </tr>
              </tfoot>
            </DataTable>
          </section>
        ))}
      </div>
    </>
  );
}

function AccountCardReport({ year }: { year: FiscalYear }) {
  const t = useTranslations("accounting");
  const tc = useTranslations("common");
  const locale = useLocale();
  const { href } = useAccounting();
  const { data: accounts } = useAccounts(year.id, true);
  const [q, setQ] = useState({ accountNumber: "", from: year.startDate, to: year.endDate });
  const { data, isLoading, error } = useAccountCard({ fiscalYearId: year.id, ...q });

  return (
    <>
      <Toolbar csv={csvUrl("account-card", { fiscalYearId: year.id, accountNumber: q.accountNumber, from: q.from, to: q.to })}>
        <Select className="w-auto max-w-full" value={q.accountNumber} onChange={(e) => setQ({ ...q, accountNumber: e.target.value })}
          aria-label={t("entry.account")}>
          <option value="">{t("reports.accountCard.choose")}</option>
          {(accounts ?? []).map((a) => <option key={a.id} value={a.number}>{a.number} – {a.name}</option>)}
        </Select>
        <Input type="date" className="w-auto" value={q.from} min={year.startDate} max={year.endDate}
          aria-label={t("reports.from")} onChange={(e) => setQ({ ...q, from: e.target.value })} />
        <Input type="date" className="w-auto" value={q.to} min={year.startDate} max={year.endDate}
          aria-label={t("reports.to")} onChange={(e) => setQ({ ...q, to: e.target.value })} />
      </Toolbar>
      {!q.accountNumber ? <EmptyState title={t("reports.accountCard.choose")} /> : <ReportState isLoading={isLoading} error={error} />}
      {data ? (
        <DataTable>
          <thead>
            <tr>
              <Th>{t("entry.accountingDate")}</Th>
              <Th>{t("entry.number")}</Th>
              <Th>{t("entry.account")}</Th>
              <Th>{t("entry.description")}</Th>
              <Th numeric>{t("entry.debit")}</Th>
              <Th numeric>{t("entry.credit")}</Th>
              <Th numeric>{t("reports.balance")}</Th>
            </tr>
          </thead>
          <tbody>
            <tr className="text-fg-muted">
              <Td colSpan={6}>{t("reports.opening")}</Td>
              <Td numeric>{formatAmount(data.openingBalance, locale)}</Td>
            </tr>
            {data.lines.map((l, i) => (
              <tr key={`${l.entryId}-${i}`}>
                <Td className="whitespace-nowrap">{formatDate(l.accountingDate, locale)}</Td>
                <Td className="font-mono whitespace-nowrap">
                  <Link className="text-accent hover:underline" href={href(`/journal/${l.entryId}`)}>{l.number}</Link>
                </Td>
                <Td className="font-mono">{l.accountNumber}</Td>
                <Td>{l.text ?? l.description}</Td>
                <Td numeric>{formatAmountOrBlank(l.debit, locale)}</Td>
                <Td numeric>{formatAmountOrBlank(l.credit, locale)}</Td>
                <Td numeric>{formatAmount(l.balance, locale)}</Td>
              </tr>
            ))}
          </tbody>
          <tfoot>
            <tr className="font-semibold">
              <Td colSpan={4}>{tc("total")}</Td>
              <Td numeric>{formatAmount(data.totalDebit, locale)}</Td>
              <Td numeric>{formatAmount(data.totalCredit, locale)}</Td>
              <Td numeric>{formatAmount(data.closingBalance, locale)}</Td>
            </tr>
          </tfoot>
        </DataTable>
      ) : null}
    </>
  );
}

function JournalReport({ year }: { year: FiscalYear }) {
  const t = useTranslations("accounting");
  const tc = useTranslations("common");
  const locale = useLocale();
  const [q, setQ] = useState({ from: year.startDate, to: year.endDate });
  const { data, isLoading, error } = useJournalReport({ fiscalYearId: year.id, ...q });

  return (
    <>
      <Toolbar csv={csvUrl("journal", { fiscalYearId: year.id, from: q.from, to: q.to })}>
        <Input type="date" className="w-auto" value={q.from} min={year.startDate} max={year.endDate}
          aria-label={t("reports.from")} onChange={(e) => setQ({ ...q, from: e.target.value })} />
        <Input type="date" className="w-auto" value={q.to} min={year.startDate} max={year.endDate}
          aria-label={t("reports.to")} onChange={(e) => setQ({ ...q, to: e.target.value })} />
      </Toolbar>
      <ReportState isLoading={isLoading} error={error} />
      {data ? (
        data.lines.length === 0 ? <EmptyState title={tc("noData")} /> : (
          <DataTable>
            <thead>
              <tr>
                <Th>{t("entry.accountingDate")}</Th>
                <Th>{t("entry.number")}</Th>
                <Th>{t("entry.description")}</Th>
                <Th>{t("entry.account")}</Th>
                <Th numeric>{t("entry.debit")}</Th>
                <Th numeric>{t("entry.credit")}</Th>
              </tr>
            </thead>
            <tbody>
              {data.lines.map((l) => (
                <tr key={`${l.entryId}-${l.lineNo}`} className={cn(l.lineNo === 1 && "border-t-2 border-line")}>
                  <Td className="whitespace-nowrap">{l.lineNo === 1 ? formatDate(l.accountingDate, locale) : ""}</Td>
                  <Td className="font-mono whitespace-nowrap">{l.lineNo === 1 ? l.number : ""}</Td>
                  <Td>{l.lineNo === 1 ? l.description : l.text}</Td>
                  <Td><span className="font-mono">{l.accountNumber}</span> <span className="text-fg-muted">{l.accountName}</span></Td>
                  <Td numeric>{formatAmountOrBlank(l.debit, locale)}</Td>
                  <Td numeric>{formatAmountOrBlank(l.credit, locale)}</Td>
                </tr>
              ))}
            </tbody>
            <tfoot>
              <tr className="font-semibold">
                <Td colSpan={4}>{tc("total")}</Td>
                <Td numeric>{formatAmount(data.totalDebit, locale)}</Td>
                <Td numeric>{formatAmount(data.totalCredit, locale)}</Td>
              </tr>
            </tfoot>
          </DataTable>
        )
      ) : null}
    </>
  );
}
