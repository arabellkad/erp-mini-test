"use client";

import { useState } from "react";
import { DateField } from "../components/DateField";
import { useLocale, useTranslations } from "next-intl";
import { formatDate, formatMonth } from "@erp/i18n";
import { Alert, Badge, Button, Card, CardBody, EmptyState, Field, Input, PageHeader, Spinner } from "@erp/ui";
import { useCreateFiscalYear, useErrorMessage, useSetPeriodLock } from "../api";
import { useAccounting } from "../context";

function nextYearDefaults(lastEnd: string | undefined): { start: string; end: string } {
  if (lastEnd) {
    const [y, m] = lastEnd.split("-").map(Number);
    const start = new Date(Date.UTC(y!, m!, 1));
    const end = new Date(Date.UTC(y! + 1, m!, 0));
    return { start: start.toISOString().slice(0, 10), end: end.toISOString().slice(0, 10) };
  }
  const year = new Date().getFullYear();
  return { start: `${year}-01-01`, end: `${year}-12-31` };
}

export function FiscalYearsPage() {
  const t = useTranslations("accounting");
  const tc = useTranslations("common");
  const locale = useLocale();
  const errorMessage = useErrorMessage();
  const { years, year, setYearId, isLoading } = useAccounting();
  const create = useCreateFiscalYear();
  const lock = useSetPeriodLock();
  const defaults = nextYearDefaults(years[0]?.endDate);
  const [form, setForm] = useState<{ start: string; end: string } | null>(null);
  const values = form ?? defaults;

  return (
    <>
      <PageHeader title={t("fiscalYear.title")} description={t("fiscalYear.description")} />

      <Card className="mb-6">
        <CardBody>
          <h2 className="mb-4 font-semibold">{t("fiscalYear.new")}</h2>
          <form
            className="grid gap-4 sm:grid-cols-[1fr_1fr_auto] sm:items-end"
            onSubmit={(e) => {
              e.preventDefault();
              create.mutate(
                { startDate: values.start, endDate: values.end },
                { onSuccess: (created) => { setForm(null); setYearId(created.id); } },
              );
            }}
          >
            <Field label={t("fiscalYear.start")} htmlFor="fy-start">
              <DateField id="fy-start" required value={values.start} onChange={(v) => setForm({ ...values, start: v })} />
            </Field>
            <Field label={t("fiscalYear.end")} htmlFor="fy-end">
              <DateField id="fy-end" required value={values.end} onChange={(v) => setForm({ ...values, end: v })} />
            </Field>
            <Button type="submit" disabled={create.isPending}>{tc("create")}</Button>
          </form>
          <p className="mt-3 text-xs text-fg-muted">{t("fiscalYear.chartHint")}</p>
          {create.error ? <Alert className="mt-4">{errorMessage(create.error)}</Alert> : null}
        </CardBody>
      </Card>

      {isLoading ? <Spinner label={tc("loading")} /> : null}
      {!isLoading && years.length === 0 ? <EmptyState title={t("fiscalYear.empty")} description={t("fiscalYear.emptyHint")} /> : null}
      {lock.error ? <Alert className="mb-4">{errorMessage(lock.error)}</Alert> : null}

      <div className="flex flex-col gap-4">
        {years.map((y) => (
          <Card key={y.id} className={y.id === year?.id ? "border-accent" : undefined}>
            <CardBody>
              <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
                <div className="flex items-center gap-3">
                  <h2 className="text-lg font-semibold">{y.code}</h2>
                  <Badge tone={y.status === "closed" ? "neutral" : "success"}>{t(`fiscalYear.status.${y.status}`)}</Badge>
                  <span className="text-sm text-fg-muted">
                    {formatDate(y.startDate, locale)} – {formatDate(y.endDate, locale)}
                  </span>
                </div>
                {y.id !== year?.id ? (
                  <Button variant="secondary" size="sm" onClick={() => setYearId(y.id)}>{t("fiscalYear.select")}</Button>
                ) : (
                  <Badge tone="info">{t("fiscalYear.selected")}</Badge>
                )}
              </div>
              <ul className="grid grid-cols-2 gap-2 sm:grid-cols-3 lg:grid-cols-4 2xl:grid-cols-6">
                {y.periods.map((p) => {
                  const locked = p.status === "locked";
                  return (
                    <li key={p.number} className="flex flex-col gap-1 rounded-md border border-line px-3 py-2 text-sm">
                      <span className="flex items-center justify-between gap-2">
                        <span className="font-medium tabular-nums">{String(p.number).padStart(2, "0")}</span>
                        <button
                          type="button"
                          disabled={y.status === "closed" || lock.isPending}
                          onClick={() => lock.mutate({ yearId: y.id, period: p.number, locked: !locked })}
                          className="-mr-1.5 whitespace-nowrap rounded px-1.5 py-0.5 text-xs font-medium hover:bg-muted disabled:opacity-50"
                          aria-label={locked ? t("period.unlock") : t("period.lock")}
                          title={locked ? t("period.unlock") : t("period.lock")}
                        >
                          {locked ? <span className="text-warning">🔒 {t("period.locked")}</span> : <span className="text-success">{t("period.open")}</span>}
                        </button>
                      </span>
                      <span className="truncate text-fg-muted">{formatMonth(p.startDate, locale)}</span>
                    </li>
                  );
                })}
              </ul>
            </CardBody>
          </Card>
        ))}
      </div>
    </>
  );
}
