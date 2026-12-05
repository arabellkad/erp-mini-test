"use client";

import { useId, useMemo, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { DateField } from "../components/DateField";
import { TemplatePicker } from "../components/TemplatePicker";
import { useLocale, useTranslations } from "next-intl";
import type { Account, AppliedPostingTemplate, JournalEntry, JournalEntryRequest } from "@erp/api-client";
import { formatAmount, formatAmountOrBlank, formatDate, parseAmount } from "@erp/i18n";
import {
  Alert, Badge, Button, Card, CardBody, ConfirmButton, DataTable, Field, Input, PageHeader, Select, Spinner, Td, Th, cn,
} from "@erp/ui";
import {
  useAccounts, useDeleteDraft, useErrorMessage, useJournalEntry, useNumberSeries, usePostEntry, useReverseEntry, useSaveDraft,
} from "../api";
import { useAccounting } from "../context";

interface LineState {
  key: number;
  accountNumber: string;
  debit: string;
  credit: string;
  text: string;
}

let nextKey = 1;
const blankLine = (): LineState => ({ key: nextKey++, accountNumber: "", debit: "", credit: "", text: "" });
const today = () => new Date().toISOString().slice(0, 10);

/** An amount as the user would type it: two decimals, the locale's decimal separator, no grouping. */
const amountInput = (value: number, locale: string) => (value ? value.toFixed(2).replace(".", locale === "en" ? "." : ",") : "");

/** Journal entry: editor for new entries and drafts, read-only view with storno for posted entries. */
export function JournalEntryPage({ entryId }: { entryId?: string }) {
  const tc = useTranslations("common");
  const { data: entry, isLoading } = useJournalEntry(entryId);
  if (entryId && isLoading) return <Spinner label={tc("loading")} />;
  if (entry && entry.status === "posted") return <PostedEntryView key={entry.id} entry={entry} />;
  return <EntryEditor key={entry?.id ?? "new"} entry={entry} />;
}

function EntryEditor({ entry }: { entry?: JournalEntry }) {
  const t = useTranslations("accounting");
  const tc = useTranslations("common");
  const locale = useLocale();
  const router = useRouter();
  const errorMessage = useErrorMessage();
  const { year, href } = useAccounting();
  const { data: accounts } = useAccounts(year?.id);
  const { data: series } = useNumberSeries(year?.id);
  const save = useSaveDraft();
  const post = usePostEntry();
  const remove = useDeleteDraft();
  const listId = useId();

  const [header, setHeader] = useState(() => ({
    documentType: entry?.documentType ?? "ID",
    documentDate: entry?.documentDate ?? today(),
    accountingDate: entry?.accountingDate ?? today(),
    description: entry?.description ?? "",
  }));
  const [lines, setLines] = useState<LineState[]>(() =>
    entry?.lines.length
      ? entry.lines.map((l) => ({
          key: nextKey++,
          accountNumber: l.accountNumber,
          debit: amountInput(l.debit, locale),
          credit: amountInput(l.credit, locale),
          text: l.text ?? "",
        }))
      : [blankLine(), blankLine()],
  );

  const postable = useMemo(() => (accounts ?? []).filter((a) => a.isPostable), [accounts]);
  const byNumber = useMemo(() => new Map((accounts ?? []).map((a) => [a.number, a] as const)), [accounts]);
  const userSeries = (series ?? []).filter((s) => s.documentType !== "UZ");

  const parsed = lines.map((l) => ({ ...l, debitValue: parseAmount(l.debit), creditValue: parseAmount(l.credit) }));
  const totalDebit = parsed.reduce((sum, l) => sum + (l.debitValue ?? 0), 0);
  const totalCredit = parsed.reduce((sum, l) => sum + (l.creditValue ?? 0), 0);
  const difference = Math.round((totalDebit - totalCredit) * 100) / 100;
  const filled = parsed.filter((l) => l.accountNumber || l.debit || l.credit);
  const hasInvalid = filled.some(
    (l) => l.debitValue === null || l.creditValue === null || !byNumber.get(l.accountNumber)?.isPostable ||
      (l.debitValue !== 0) === (l.creditValue !== 0),
  );
  const canPost = filled.length >= 2 && difference === 0 && totalDebit !== 0 && !hasInvalid;

  function request(): JournalEntryRequest {
    return {
      ...header,
      externalReference: entry?.externalReference ?? null,
      lines: filled.map((l) => ({
        accountNumber: l.accountNumber,
        debit: l.debitValue ?? 0,
        credit: l.creditValue ?? 0,
        text: l.text || null,
      })),
    };
  }

  /** Replaces the lines with those of a predkontácia; fills the document type and description when sensible. */
  function applyTemplate(applied: AppliedPostingTemplate) {
    setLines(applied.lines.map((l) => ({
      key: nextKey++, accountNumber: l.accountNumber, debit: amountInput(l.debit, locale), credit: amountInput(l.credit, locale), text: l.text ?? "",
    })));
    setHeader((h) => ({
      ...h,
      documentType: applied.documentType && userSeries.some((s) => s.documentType === applied.documentType)
        ? applied.documentType : h.documentType,
      description: h.description || applied.description,
    }));
  }

  function update(key: number, patch: Partial<LineState>) {
    setLines((current) => current.map((l) => (l.key === key ? { ...l, ...patch } : l)));
  }

  async function saveDraft(thenPost: boolean) {
    const saved = await save.mutateAsync({ id: entry?.id, body: request() });
    if (thenPost) {
      await post.mutateAsync(saved.id);
    }
    router.push(href(`/journal/${saved.id}`));
  }

  const error = save.error ?? post.error ?? remove.error;
  const busy = save.isPending || post.isPending || remove.isPending;

  return (
    <>
      <PageHeader
        title={entry ? t("entry.editDraft") : t("journal.new")}
        description={t("entry.editorHint")}
        actions={<Link href={href("/journal")}><Button variant="secondary">{tc("back")}</Button></Link>}
      />
      <form
        onSubmit={(e) => {
          e.preventDefault();
          void saveDraft(true).catch(() => undefined);
        }}
      >
        <Card className="mb-4">
          <CardBody className="grid gap-4 sm:grid-cols-2 lg:grid-cols-[12rem_10rem_10rem_1fr]">
            <Field label={t("entry.documentType")} htmlFor="e-type">
              <Select id="e-type" value={header.documentType} onChange={(e) => setHeader({ ...header, documentType: e.target.value })}>
                {userSeries.map((s) => <option key={s.id} value={s.documentType}>{s.documentType} – {s.name}</option>)}
              </Select>
            </Field>
            <Field label={t("entry.documentDate")} htmlFor="e-docdate">
              <DateField id="e-docdate" required value={header.documentDate}
                onChange={(v) => setHeader({ ...header, documentDate: v })} />
            </Field>
            <Field label={t("entry.accountingDate")} htmlFor="e-accdate">
              <DateField id="e-accdate" required value={header.accountingDate}
                min={year?.startDate} max={year?.endDate}
                onChange={(v) => setHeader({ ...header, accountingDate: v })} />
            </Field>
            <Field label={t("entry.description")} htmlFor="e-desc">
              <Input id="e-desc" required maxLength={500} value={header.description}
                onChange={(e) => setHeader({ ...header, description: e.target.value })} />
            </Field>
          </CardBody>
        </Card>

        <TemplatePicker date={header.documentDate} onApply={applyTemplate} />

        <datalist id={listId}>
          {postable.map((a) => <option key={a.id} value={a.number}>{a.name}</option>)}
        </datalist>

        <DataTable>
          <thead>
            <tr>
              <Th className="w-10">#</Th>
              <Th className="min-w-56">{t("entry.account")}</Th>
              <Th numeric className="w-36">{t("entry.debit")}</Th>
              <Th numeric className="w-36">{t("entry.credit")}</Th>
              <Th className="min-w-48">{t("entry.lineText")}</Th>
              <Th className="w-10"><span className="sr-only">{tc("actions")}</span></Th>
            </tr>
          </thead>
          <tbody>
            {parsed.map((l, index) => {
              const account: Account | undefined = byNumber.get(l.accountNumber);
              const accountError = l.accountNumber.length >= 3 && (!account || !account.isPostable);
              return (
                <tr key={l.key}>
                  <Td className="text-fg-muted tabular-nums">{index + 1}</Td>
                  <Td>
                    <Input list={listId} inputMode="numeric" aria-label={`${t("entry.account")} ${index + 1}`}
                      aria-invalid={accountError || undefined} className="font-mono" value={l.accountNumber}
                      onChange={(e) => update(l.key, { accountNumber: e.target.value.replace(/\D/g, "").slice(0, 9) })} />
                    <p className={cn("mt-1 truncate text-xs", accountError ? "text-danger" : "text-fg-muted")}>
                      {accountError ? (account ? t("entry.notPostable") : t("entry.unknownAccount")) : account?.name ?? " "}
                    </p>
                  </Td>
                  <Td>
                    <Input inputMode="decimal" className="text-right tabular-nums" aria-label={`${t("entry.debit")} ${index + 1}`}
                      aria-invalid={l.debitValue === null || undefined} value={l.debit}
                      onChange={(e) => update(l.key, { debit: e.target.value, ...(e.target.value ? { credit: "" } : {}) })} />
                  </Td>
                  <Td>
                    <Input inputMode="decimal" className="text-right tabular-nums" aria-label={`${t("entry.credit")} ${index + 1}`}
                      aria-invalid={l.creditValue === null || undefined} value={l.credit}
                      onChange={(e) => update(l.key, { credit: e.target.value, ...(e.target.value ? { debit: "" } : {}) })} />
                  </Td>
                  <Td>
                    <Input aria-label={`${t("entry.lineText")} ${index + 1}`} value={l.text} maxLength={500}
                      onChange={(e) => update(l.key, { text: e.target.value })} />
                  </Td>
                  <Td>
                    <Button type="button" variant="ghost" size="sm" aria-label={t("entry.removeLine")} disabled={lines.length <= 1}
                      onClick={() => setLines((current) => current.filter((x) => x.key !== l.key))}>✕</Button>
                  </Td>
                </tr>
              );
            })}
          </tbody>
          <tfoot>
            <tr className="font-semibold">
              <Td colSpan={2}>
                <Button type="button" variant="secondary" size="sm" onClick={() => setLines((c) => [...c, blankLine()])}>
                  + {t("entry.addLine")}
                </Button>
              </Td>
              <Td numeric>{formatAmount(totalDebit, locale)}</Td>
              <Td numeric>{formatAmount(totalCredit, locale)}</Td>
              <Td colSpan={2} className={difference === 0 ? "text-success" : "text-danger"}>
                {difference === 0 ? t("entry.balanced") : t("entry.difference", { amount: formatAmount(difference, locale) })}
              </Td>
            </tr>
          </tfoot>
        </DataTable>

        {error ? <Alert className="mt-4">{errorMessage(error)}</Alert> : null}

        <div className="mt-4 flex flex-wrap justify-between gap-2">
          <div>
            {entry ? (
              <ConfirmButton label={t("entry.deleteDraft")} confirmLabel={tc("confirm")} cancelLabel={tc("cancel")}
                onConfirm={() => remove.mutate(entry.id, { onSuccess: () => router.push(href("/journal")) })} />
            ) : null}
          </div>
          <div className="flex gap-2">
            <Button type="button" variant="secondary" disabled={busy || filled.length === 0}
              onClick={() => void saveDraft(false).catch(() => undefined)}>
              {t("entry.saveDraft")}
            </Button>
            <Button type="submit" disabled={busy || !canPost}>{t("entry.post")}</Button>
          </div>
        </div>
      </form>
    </>
  );
}

function PostedEntryView({ entry }: { entry: JournalEntry }) {
  const t = useTranslations("accounting");
  const tc = useTranslations("common");
  const locale = useLocale();
  const router = useRouter();
  const errorMessage = useErrorMessage();
  const { href, year } = useAccounting();
  const reverse = useReverseEntry();
  const [reverseDate, setReverseDate] = useState(entry.accountingDate);
  const [asking, setAsking] = useState(false);

  const canReverse = entry.kind === "regular" && !entry.reversedById && year?.status === "open";

  return (
    <>
      <PageHeader
        title={`${entry.number} – ${entry.description}`}
        actions={<Link href={href("/journal")}><Button variant="secondary">{tc("back")}</Button></Link>}
      />
      <Card className="mb-4">
        <CardBody className="grid gap-4 text-sm sm:grid-cols-2 lg:grid-cols-4">
          <Info label={t("entry.documentType")} value={entry.documentType} />
          <Info label={t("entry.documentDate")} value={formatDate(entry.documentDate, locale)} />
          <Info label={t("entry.accountingDate")} value={formatDate(entry.accountingDate, locale)} />
          <div>
            <p className="text-fg-muted">{t("entry.status")}</p>
            <p className="mt-1 flex flex-wrap gap-1">
              <Badge tone="success">{t("entry.statuses.posted")}</Badge>
              {entry.kind !== "regular" ? <Badge tone="info">{t(`entry.kinds.${entry.kind}`)}</Badge> : null}
              {entry.reversedById ? <Badge tone="danger">{t("entry.reversed")}</Badge> : null}
            </p>
          </div>
          {entry.reversalOfId ? (
            <Link className="text-accent hover:underline" href={href(`/journal/${entry.reversalOfId}`)}>{t("entry.showOriginal")}</Link>
          ) : null}
          {entry.reversedById ? (
            <Link className="text-accent hover:underline" href={href(`/journal/${entry.reversedById}`)}>{t("entry.showReversal")}</Link>
          ) : null}
          {entry.externalReference ? <Info label={t("entry.externalReference")} value={entry.externalReference} /> : null}
        </CardBody>
      </Card>

      <DataTable>
        <thead>
          <tr>
            <Th>#</Th>
            <Th>{t("entry.account")}</Th>
            <Th>{t("account.name")}</Th>
            <Th numeric>{t("entry.debit")}</Th>
            <Th numeric>{t("entry.credit")}</Th>
            <Th>{t("entry.lineText")}</Th>
          </tr>
        </thead>
        <tbody>
          {entry.lines.map((l) => (
            <tr key={l.id}>
              <Td className="text-fg-muted">{l.lineNo}</Td>
              <Td className="font-mono">{l.accountNumber}</Td>
              <Td>{l.accountName}</Td>
              <Td numeric>{formatAmountOrBlank(l.debit, locale)}</Td>
              <Td numeric>{formatAmountOrBlank(l.credit, locale)}</Td>
              <Td>{l.text}</Td>
            </tr>
          ))}
        </tbody>
        <tfoot>
          <tr className="font-semibold">
            <Td colSpan={3}>{tc("total")}</Td>
            <Td numeric>{formatAmount(entry.totalDebit, locale)}</Td>
            <Td numeric>{formatAmount(entry.totalCredit, locale)}</Td>
            <Td />
          </tr>
        </tfoot>
      </DataTable>

      {canReverse ? (
        <Card className="mt-4">
          <CardBody>
            <h2 className="font-semibold">{t("entry.reverseTitle")}</h2>
            <p className="mb-4 mt-1 text-sm text-fg-muted">{t("entry.reverseHint")}</p>
            <div className="flex flex-wrap items-end gap-3">
              <Field label={t("entry.accountingDate")} htmlFor="rev-date">
                <DateField id="rev-date" value={reverseDate} min={year?.startDate} max={year?.endDate}
                  onChange={(v) => setReverseDate(v)} />
              </Field>
              {!asking ? (
                <Button variant="secondary" onClick={() => setAsking(true)}>{t("entry.reverse")}</Button>
              ) : (
                <>
                  <Button variant="danger" disabled={reverse.isPending}
                    onClick={() => reverse.mutate({ id: entry.id, accountingDate: reverseDate },
                      { onSuccess: (r) => router.push(href(`/journal/${r.id}`)) })}>
                    {t("entry.confirmReverse")}
                  </Button>
                  <Button variant="ghost" onClick={() => setAsking(false)}>{tc("cancel")}</Button>
                </>
              )}
            </div>
            {reverse.error ? <Alert className="mt-4">{errorMessage(reverse.error)}</Alert> : null}
          </CardBody>
        </Card>
      ) : null}
    </>
  );
}

function Info({ label, value }: { label: string; value: string }) {
  return (
    <div>
      <p className="text-fg-muted">{label}</p>
      <p className="mt-1 font-medium">{value}</p>
    </div>
  );
}
