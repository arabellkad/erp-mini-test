"use client";

import { useState } from "react";
import { useLocale, useTranslations } from "next-intl";
import { formatAmount, formatAmountOrBlank } from "@erp/i18n";
import { Alert, Badge, Button, Card, CardBody, DataTable, EmptyState, PageHeader, Spinner, Td, Th } from "@erp/ui";
import { useClosingPreview, useCloseYear, useErrorMessage, useReopenYear } from "../api";
import { FiscalYearSelect, useAccounting } from "../context";

/** Year-closing wizard: checks → preview of the generated entries → close (or reopen). */
export function YearClosingPage() {
  const t = useTranslations("accounting");
  const tc = useTranslations("common");
  const locale = useLocale();
  const errorMessage = useErrorMessage();
  const { year, setYearId } = useAccounting();
  const isOpen = year?.status === "open";
  const { data: preview, isLoading, error } = useClosingPreview(year?.id, isOpen);
  const close = useCloseYear();
  const reopen = useReopenYear();
  const [confirming, setConfirming] = useState(false);

  return (
    <>
      <PageHeader title={t("closing.title")} description={t("closing.description")} actions={<FiscalYearSelect />} />
      {!year ? <EmptyState title={t("fiscalYear.empty")} /> : null}

      {year && !isOpen ? (
        <Card>
          <CardBody>
            <div className="flex flex-wrap items-center gap-3">
              <Badge>{t("fiscalYear.status.closed")}</Badge>
              <p className="text-sm">{t("closing.closedInfo", { year: year.code })}</p>
            </div>
            <p className="mt-3 text-sm text-fg-muted">{t("closing.reopenHint")}</p>
            <div className="mt-4">
              {!confirming ? (
                <Button variant="secondary" onClick={() => setConfirming(true)}>{t("closing.reopen")}</Button>
              ) : (
                <span className="flex gap-2">
                  <Button variant="danger" disabled={reopen.isPending}
                    onClick={() => reopen.mutate(year.id, { onSuccess: () => setConfirming(false) })}>{t("closing.confirmReopen")}</Button>
                  <Button variant="ghost" onClick={() => setConfirming(false)}>{tc("cancel")}</Button>
                </span>
              )}
            </div>
            {reopen.error ? <Alert className="mt-4">{errorMessage(reopen.error)}</Alert> : null}
          </CardBody>
        </Card>
      ) : null}

      {year && isOpen ? (
        <>
          {isLoading ? <Spinner label={tc("loading")} /> : null}
          {error ? <Alert>{errorMessage(error)}</Alert> : null}
          {preview ? (
            <>
              <ol className="mb-6 grid gap-3 sm:grid-cols-3">
                <Check ok={preview.draftEntries === 0} title={t("closing.checkDrafts")}
                  detail={preview.draftEntries === 0 ? t("closing.noDrafts") : t("closing.drafts", { count: preview.draftEntries })} />
                <Check ok title={t("closing.checkPeriods")}
                  detail={preview.openPeriods === 0 ? t("closing.allLocked") : t("closing.willLock", { count: preview.openPeriods })} />
                <Check ok title={t("closing.checkNextYear")}
                  detail={preview.nextYearExists ? t("closing.nextYearExists") : t("closing.nextYearCreated")} />
              </ol>

              <Card className="mb-6">
                <CardBody className="flex flex-wrap items-baseline justify-between gap-2">
                  <span className="text-sm text-fg-muted">{preview.profit >= 0 ? t("closing.profit") : t("closing.loss")}</span>
                  <span className={preview.profit >= 0 ? "text-2xl font-semibold text-success tabular-nums" : "text-2xl font-semibold text-danger tabular-nums"}>
                    {formatAmount(Math.abs(preview.profit), locale)} €
                  </span>
                </CardBody>
              </Card>

              <h2 className="mb-3 font-semibold">{t("closing.entriesPreview")}</h2>
              <div className="mb-6 flex flex-col gap-4">
                {[...preview.closingEntries, preview.openingEntry].filter((e) => e.lines.length > 0).map((e) => (
                  <section key={e.description}>
                    <h3 className="mb-2 text-sm font-medium">{e.description}</h3>
                    <DataTable>
                      <thead>
                        <tr>
                          <Th>{t("entry.account")}</Th>
                          <Th>{t("account.name")}</Th>
                          <Th numeric>{t("entry.debit")}</Th>
                          <Th numeric>{t("entry.credit")}</Th>
                        </tr>
                      </thead>
                      <tbody>
                        {e.lines.map((l, i) => (
                          <tr key={i}>
                            <Td className="font-mono">{l.accountNumber}</Td>
                            <Td>{l.accountName}</Td>
                            <Td numeric>{formatAmountOrBlank(l.debit, locale)}</Td>
                            <Td numeric>{formatAmountOrBlank(l.credit, locale)}</Td>
                          </tr>
                        ))}
                      </tbody>
                    </DataTable>
                  </section>
                ))}
              </div>

              <Card>
                <CardBody>
                  <p className="mb-4 text-sm">{t("closing.confirmText", { year: year.code })}</p>
                  {!confirming ? (
                    <Button disabled={preview.draftEntries > 0} onClick={() => setConfirming(true)}>{t("closing.close")}</Button>
                  ) : (
                    <span className="flex flex-wrap gap-2">
                      <Button variant="danger" disabled={close.isPending}
                        onClick={() => close.mutate(year.id, {
                          onSuccess: (result) => { setConfirming(false); setYearId(result.nextFiscalYearId); },
                        })}>
                        {t("closing.confirmClose", { year: year.code })}
                      </Button>
                      <Button variant="ghost" onClick={() => setConfirming(false)}>{tc("cancel")}</Button>
                    </span>
                  )}
                  {close.error ? <Alert className="mt-4">{errorMessage(close.error)}</Alert> : null}
                  {close.isSuccess ? <Alert tone="success" className="mt-4">{t("closing.done")}</Alert> : null}
                </CardBody>
              </Card>
            </>
          ) : null}
        </>
      ) : null}
    </>
  );
}

function Check({ ok, title, detail }: { ok: boolean; title: string; detail: string }) {
  return (
    <li className="rounded-lg border border-line bg-surface p-4">
      <p className="flex items-center gap-2 font-medium">
        <span aria-hidden className={ok ? "text-success" : "text-danger"}>{ok ? "✓" : "✕"}</span>
        {title}
      </p>
      <p className="mt-1 text-sm text-fg-muted">{detail}</p>
    </li>
  );
}
