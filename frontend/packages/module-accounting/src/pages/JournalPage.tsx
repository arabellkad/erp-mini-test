"use client";

import { useState } from "react";
import Link from "next/link";
import { useLocale, useTranslations } from "next-intl";
import { formatAmount, formatDate } from "@erp/i18n";
import { Badge, Button, DataTable, EmptyState, Input, PageHeader, Select, Spinner, Td, Th } from "@erp/ui";
import { useJournalEntries, useNumberSeries } from "../api";
import { FiscalYearSelect, useAccounting } from "../context";

export function JournalPage() {
  const t = useTranslations("accounting");
  const tc = useTranslations("common");
  const locale = useLocale();
  const { year, href } = useAccounting();
  const [filter, setFilter] = useState({ status: "", documentType: "", search: "", page: 1 });
  const { data, isLoading, isFetching } = useJournalEntries({ fiscalYearId: year?.id, ...filter });
  const { data: series } = useNumberSeries(year?.id);
  const pages = data ? Math.max(1, Math.ceil(data.totalCount / data.pageSize)) : 1;

  return (
    <>
      <PageHeader
        title={t("journal.title")}
        description={t("journal.description")}
        actions={
          <>
            <FiscalYearSelect />
            {year?.status === "open" ? (
              <Link href={href("/journal/new")}><Button>{t("journal.new")}</Button></Link>
            ) : null}
          </>
        }
      />
      {!year ? <EmptyState title={t("fiscalYear.empty")} /> : (
        <>
          <div className="mb-4 flex flex-wrap gap-2">
            <Input className="max-w-xs" placeholder={t("journal.searchPlaceholder")} value={filter.search}
              onChange={(e) => setFilter({ ...filter, search: e.target.value, page: 1 })} />
            <Select className="w-auto" value={filter.status} onChange={(e) => setFilter({ ...filter, status: e.target.value, page: 1 })}
              aria-label={t("entry.status")}>
              <option value="">{t("journal.allStatuses")}</option>
              <option value="draft">{t("entry.statuses.draft")}</option>
              <option value="posted">{t("entry.statuses.posted")}</option>
            </Select>
            <Select className="w-auto" value={filter.documentType} onChange={(e) => setFilter({ ...filter, documentType: e.target.value, page: 1 })}
              aria-label={t("entry.documentType")}>
              <option value="">{t("journal.allTypes")}</option>
              {(series ?? []).map((s) => <option key={s.id} value={s.documentType}>{s.documentType} – {s.name}</option>)}
            </Select>
          </div>

          {isLoading ? <Spinner label={tc("loading")} /> : data && data.items.length === 0 ? (
            <EmptyState title={t("journal.empty")} />
          ) : data ? (
            <>
              <DataTable className={isFetching ? "opacity-70" : undefined}>
                <thead>
                  <tr>
                    <Th>{t("entry.accountingDate")}</Th>
                    <Th>{t("entry.number")}</Th>
                    <Th>{t("entry.documentType")}</Th>
                    <Th>{t("entry.description")}</Th>
                    <Th numeric>{t("entry.amount")}</Th>
                    <Th>{t("entry.status")}</Th>
                  </tr>
                </thead>
                <tbody>
                  {data.items.map((e) => (
                    <tr key={e.id} className="hover:bg-muted/60">
                      <Td className="whitespace-nowrap">{formatDate(e.accountingDate, locale)}</Td>
                      <Td className="font-mono whitespace-nowrap">
                        <Link className="text-accent hover:underline" href={href(`/journal/${e.id}`)}>{e.number ?? t("entry.noNumber")}</Link>
                      </Td>
                      <Td>{e.documentType}</Td>
                      <Td>{e.description}</Td>
                      <Td numeric>{formatAmount(e.totalDebit, locale)}</Td>
                      <Td className="whitespace-nowrap">
                        <span className="flex gap-1">
                          <Badge tone={e.status === "draft" ? "warning" : "success"}>{t(`entry.statuses.${e.status}`)}</Badge>
                          {e.kind !== "regular" ? <Badge tone="info">{t(`entry.kinds.${e.kind}`)}</Badge> : null}
                          {e.isReversed ? <Badge tone="danger">{t("entry.reversed")}</Badge> : null}
                        </span>
                      </Td>
                    </tr>
                  ))}
                </tbody>
              </DataTable>
              <div className="mt-4 flex items-center justify-between text-sm text-fg-muted">
                <span>{t("journal.count", { count: data.totalCount })}</span>
                <span className="flex items-center gap-2">
                  <Button variant="secondary" size="sm" disabled={filter.page <= 1} onClick={() => setFilter({ ...filter, page: filter.page - 1 })}>‹</Button>
                  {filter.page} / {pages}
                  <Button variant="secondary" size="sm" disabled={filter.page >= pages} onClick={() => setFilter({ ...filter, page: filter.page + 1 })}>›</Button>
                </span>
              </div>
            </>
          ) : null}
        </>
      )}
    </>
  );
}
