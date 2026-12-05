"use client";

import { useId, useMemo, useState } from "react";
import { useLocale, useTranslations } from "next-intl";
import type { PostingTemplate } from "@erp/api-client";
import { parseAmount } from "@erp/i18n";
import {
  Alert, Badge, Button, Card, CardBody, ConfirmButton, DataTable, EmptyState, Field, Input, PageHeader, Select, Spinner, Td, Th, cn,
} from "@erp/ui";
import {
  templateAgendas, useAccounts, useAddStandardTemplates, useDeletePostingTemplate, useErrorMessage, useNumberSeries,
  usePostingTemplates, useSavePostingTemplate, useVatRates, vatKinds, type TemplateAgenda, type VatKind,
} from "../api";
import { useAccounting } from "../context";

type Side = "debit" | "credit";
type AmountKind = "total" | "base" | "vat" | "manual";

const amountKinds: readonly AmountKind[] = ["total", "base", "vat", "manual"];

/** Predkontácie: list grouped by agenda, with an editor for new and existing templates. */
export function PostingTemplatesPage() {
  const t = useTranslations("accounting");
  const tc = useTranslations("common");
  const locale = useLocale();
  const errorMessage = useErrorMessage();
  const [agenda, setAgenda] = useState<TemplateAgenda | "all">("all");
  const [showInactive, setShowInactive] = useState(false);
  const [editing, setEditing] = useState<PostingTemplate | "new" | null>(null);
  const { data: templates, isLoading } = usePostingTemplates({ includeInactive: true });
  const addStandard = useAddStandardTemplates();
  const remove = useDeletePostingTemplate();

  const groups = useMemo(() => {
    const visible = (templates ?? []).filter((x) => (showInactive || x.isActive) && (agenda === "all" || x.agenda === agenda));
    return templateAgendas
      .map((a) => ({ agenda: a, items: visible.filter((x) => x.agenda === a) }))
      .filter((g) => g.items.length > 0);
  }, [templates, agenda, showInactive]);

  const startEditing = (value: PostingTemplate | "new") => {
    setEditing(value);
    window.scrollTo({ top: 0, behavior: "smooth" });
  };

  return (
    <>
      <PageHeader
        title={t("templates.title")}
        description={t("templates.description")}
        actions={
          <>
            <Button variant="secondary" disabled={addStandard.isPending} onClick={() => addStandard.mutate()}>
              {t("templates.addStandard")}
            </Button>
            <Button onClick={() => startEditing("new")}>{t("templates.new")}</Button>
          </>
        }
      />
      {addStandard.error ?? remove.error ? <Alert className="mb-4">{errorMessage(addStandard.error ?? remove.error)}</Alert> : null}

      {editing ? (
        <TemplateEditor
          key={editing === "new" ? "new" : editing.id}
          template={editing === "new" ? undefined : editing}
          onDone={() => setEditing(null)}
        />
      ) : null}

      <div className="mb-4 flex flex-wrap items-center gap-2">
        <div className="flex flex-wrap gap-1" role="tablist" aria-label={t("templates.agenda")}>
          {(["all", ...templateAgendas] as const).map((a) => (
            <button
              key={a}
              role="tab"
              aria-selected={agenda === a}
              onClick={() => setAgenda(a)}
              className={cn(
                "rounded-md px-3 py-1.5 text-sm",
                agenda === a ? "bg-accent text-accent-fg" : "border border-line bg-surface hover:bg-muted",
              )}
            >
              {a === "all" ? t("templates.all") : t(`templates.agendas.${a}`)}
            </button>
          ))}
        </div>
        <label className="flex items-center gap-2 text-sm text-fg-muted">
          <input type="checkbox" checked={showInactive} onChange={(e) => setShowInactive(e.target.checked)} />
          {t("templates.showInactive")}
        </label>
      </div>

      {isLoading ? <Spinner label={tc("loading")} /> : null}
      {templates && templates.length === 0 ? (
        <EmptyState
          title={t("templates.empty")}
          description={t("templates.emptyHint")}
          action={<Button onClick={() => addStandard.mutate()} disabled={addStandard.isPending}>{t("templates.addStandard")}</Button>}
        />
      ) : null}

      <div className="flex flex-col gap-6">
        {groups.map((g) => (
          <section key={g.agenda}>
            <h2 className="mb-2 font-semibold">{t(`templates.agendas.${g.agenda}`)}</h2>
            <DataTable>
              <thead>
                <tr>
                  <Th className="w-28">{t("templates.code")}</Th>
                  <Th>{t("templates.name")}</Th>
                  <Th className="w-24">{t("templates.documentType")}</Th>
                  <Th className="w-24">{t("templates.vat")}</Th>
                  <Th>{t("templates.posting")}</Th>
                  <Th className="w-40"><span className="sr-only">{tc("actions")}</span></Th>
                </tr>
              </thead>
              <tbody>
                {g.items.map((x) => (
                  <tr key={x.id} className={cn(!x.isActive && "opacity-60")}>
                    <Td className="whitespace-nowrap font-mono">{x.code}</Td>
                    <Td>
                      {x.name}
                      {!x.isActive ? <Badge className="ml-2">{t("templates.inactive")}</Badge> : null}
                    </Td>
                    <Td>{x.documentType ?? "—"}</Td>
                    <Td className="whitespace-nowrap tabular-nums">
                      {x.vatKind === null ? "—" : x.currentVatRate === null ? t(`templates.vatKinds.${x.vatKind}`) : formatPercent(x.currentVatRate, locale)}
                      {x.reverseCharge ? <Badge className="ml-2" title={t("templates.reverseCharge")}>{t("templates.reverseChargeShort")}</Badge> : null}
                    </Td>
                    <Td><PostingSummary template={x} /></Td>
                    <Td className="whitespace-nowrap text-right">
                      <Button variant="ghost" size="sm" onClick={() => startEditing(x)}>{tc("edit")}</Button>
                      <ConfirmButton label={tc("delete")} confirmLabel={tc("confirm")} cancelLabel={tc("cancel")}
                        onConfirm={() => remove.mutate(x.id)} />
                    </Td>
                  </tr>
                ))}
              </tbody>
            </DataTable>
          </section>
        ))}
      </div>
    </>
  );
}

export function formatPercent(value: number, locale: string) {
  return new Intl.NumberFormat(locale, { style: "percent", maximumFractionDigits: 2 }).format(value / 100);
}

/** "MD 112 základ, 343 DPH · D 321 celkom" */
function PostingSummary({ template }: { template: PostingTemplate }) {
  const t = useTranslations("accounting");
  const side = (s: Side) =>
    template.lines.filter((l) => l.side === s).map((l) => (
      <span key={l.lineNo} className="mr-2 whitespace-nowrap">
        <span className="font-mono">{l.accountNumber}</span>
        <span className="ml-1 text-xs text-fg-muted">{t(`templates.amountsShort.${l.amount}`)}</span>
      </span>
    ));
  return (
    <span className="text-sm">
      <span className="mr-1 font-medium text-fg-muted">{t("entry.debit")}</span>{side("debit")}
      <span className="mx-1 text-fg-muted">·</span>
      <span className="mr-1 font-medium text-fg-muted">{t("entry.credit")}</span>{side("credit")}
    </span>
  );
}

interface LineState {
  key: number;
  accountNumber: string;
  side: Side;
  amount: AmountKind;
  text: string;
}

let nextKey = 1;

function TemplateEditor({ template, onDone }: { template?: PostingTemplate; onDone: () => void }) {
  const t = useTranslations("accounting");
  const tc = useTranslations("common");
  const locale = useLocale();
  const errorMessage = useErrorMessage();
  const { year } = useAccounting();
  const { data: accounts } = useAccounts(year?.id);
  const { data: series } = useNumberSeries(year?.id);
  const save = useSavePostingTemplate();
  const listId = useId();
  const { data: rates } = useVatRates();

  const [form, setForm] = useState(() => ({
    code: template?.code ?? "",
    sk: template?.names.sk ?? "",
    en: template?.names.en ?? "",
    agenda: (template?.agenda ?? "general") as TemplateAgenda,
    documentType: template?.documentType ?? "",
    description: template?.description ?? "",
    vatKind: (template?.vatKind ?? "") as VatKind | "",
    customRate: template?.vatRate === null || template?.vatRate === undefined ? "" : String(template.vatRate).replace(".", locale === "en" ? "." : ","),
    reverseCharge: template?.reverseCharge ?? false,
    isActive: template?.isActive ?? true,
  }));
  const [lines, setLines] = useState<LineState[]>(() =>
    template?.lines.length
      ? template.lines.map((l) => ({
          key: nextKey++, accountNumber: l.accountNumber, side: l.side as Side, amount: l.amount as AmountKind, text: l.text ?? "",
        }))
      : [
          { key: nextKey++, accountNumber: "", side: "debit", amount: "total", text: "" },
          { key: nextKey++, accountNumber: "", side: "credit", amount: "total", text: "" },
        ],
  );

  const byNumber = useMemo(() => new Map((accounts ?? []).map((a) => [a.number, a] as const)), [accounts]);
  const documentTypes = useMemo(() => {
    const codes = (series ?? []).map((s) => s.documentType).filter((c) => c !== "UZ" && c !== "OT");
    return form.documentType && !codes.includes(form.documentType) ? [...codes, form.documentType] : codes;
  }, [series, form.documentType]);

  const customRate = parseAmount(form.customRate);
  const vatInvalid = form.vatKind === "custom" && (form.customRate.trim() === "" || customRate === null || customRate < 0 || customRate > 100);
  const hasVat = form.vatKind !== "" && !vatInvalid;
  const reverseCharge = hasVat && form.reverseCharge;
  const balance = useMemo(() => {
    if (lines.some((l) => l.amount === "manual")) return "manual" as const;
    let bases = 0;
    let vats = 0;
    for (const l of lines) {
      const sign = l.side === "debit" ? 1 : -1;
      if (l.amount === "total" || l.amount === "base") bases += sign;
      // With reverse charge the total is the base alone; the VAT is self-assessed on both sides.
      if (l.amount === "vat" || (l.amount === "total" && !reverseCharge)) vats += sign;
    }
    return bases === 0 && vats === 0 ? ("balanced" as const) : ("unbalanced" as const);
  }, [lines, reverseCharge]);
  const vatLinesWithoutRate = !hasVat && lines.some((l) => l.amount === "base" || l.amount === "vat");

  function update(key: number, patch: Partial<LineState>) {
    setLines((current) => current.map((l) => (l.key === key ? { ...l, ...patch } : l)));
  }

  return (
    <Card className="mb-6">
      <CardBody>
        <h2 className="mb-4 font-semibold">{template ? t("templates.edit") : t("templates.new")}</h2>
        <form
          onSubmit={(e) => {
            e.preventDefault();
            const names: Record<string, string> = { ...template?.names, sk: form.sk.trim(), en: form.en.trim() };
            for (const k of Object.keys(names)) if (!names[k]) delete names[k];
            save.mutate(
              {
                id: template?.id,
                body: {
                  code: form.code.trim(),
                  names,
                  agenda: form.agenda,
                  documentType: form.documentType || null,
                  description: form.description.trim() || null,
                  vatKind: hasVat ? form.vatKind : null,
                  vatRate: hasVat && form.vatKind === "custom" ? customRate : null,
                  reverseCharge,
                  isActive: form.isActive,
                  lines: lines.map((l) => ({ accountNumber: l.accountNumber, side: l.side, amount: l.amount, text: l.text.trim() || null })),
                },
              },
              { onSuccess: onDone },
            );
          }}
        >
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-[9rem_1fr_1fr]">
            <Field label={t("templates.code")} htmlFor="tpl-code">
              <Input id="tpl-code" required maxLength={15} pattern="[A-Za-z0-9._\-]{1,15}" className="font-mono" value={form.code}
                onChange={(e) => setForm({ ...form, code: e.target.value.replace(/\s/g, "") })} />
            </Field>
            <Field label={`${t("templates.name")} (SK)`} htmlFor="tpl-sk">
              <Input id="tpl-sk" required maxLength={200} value={form.sk} onChange={(e) => setForm({ ...form, sk: e.target.value })} />
            </Field>
            <Field label={`${t("templates.name")} (EN)`} htmlFor="tpl-en">
              <Input id="tpl-en" maxLength={200} value={form.en} onChange={(e) => setForm({ ...form, en: e.target.value })} />
            </Field>
          </div>
          <div className="mt-4 grid gap-4 sm:grid-cols-2 lg:grid-cols-[1fr_9rem_17rem_1fr]">
            <Field label={t("templates.agenda")} htmlFor="tpl-agenda">
              <Select id="tpl-agenda" value={form.agenda} onChange={(e) => setForm({ ...form, agenda: e.target.value as TemplateAgenda })}>
                {templateAgendas.map((a) => <option key={a} value={a}>{t(`templates.agendas.${a}`)}</option>)}
              </Select>
            </Field>
            <Field label={t("templates.documentType")} htmlFor="tpl-doctype">
              <Select id="tpl-doctype" value={form.documentType} onChange={(e) => setForm({ ...form, documentType: e.target.value })}>
                <option value="">{t("templates.anyDocumentType")}</option>
                {documentTypes.map((c) => <option key={c} value={c}>{c}</option>)}
              </Select>
            </Field>
            <Field label={t("templates.vatRate")} htmlFor="tpl-vat" hint={t("templates.vatKindHint")}>
              <div className="flex gap-2">
                <Select id="tpl-vat" value={form.vatKind} onChange={(e) => setForm({ ...form, vatKind: e.target.value as VatKind | "" })}>
                  <option value="">{t("templates.noVat")}</option>
                  {vatKinds.map((k) => {
                    const rate = rates?.find((r) => r.kind === k);
                    if (k !== "custom" && !rate && form.vatKind !== k) return null;
                    return (
                      <option key={k} value={k}>
                        {t(`templates.vatKinds.${k}`)}{rate ? ` (${formatPercent(rate.rate, locale)})` : ""}
                      </option>
                    );
                  })}
                </Select>
                {form.vatKind === "custom" ? (
                  <Input aria-label={t("templates.customRate")} inputMode="decimal" className="w-20 text-right tabular-nums"
                    aria-invalid={vatInvalid || undefined} value={form.customRate}
                    onChange={(e) => setForm({ ...form, customRate: e.target.value })} />
                ) : null}
              </div>
              {form.vatKind !== "" ? (
                <label className="mt-2 flex items-center gap-2 text-sm">
                  <input type="checkbox" checked={form.reverseCharge} onChange={(e) => setForm({ ...form, reverseCharge: e.target.checked })} />
                  {t("templates.reverseCharge")}
                </label>
              ) : null}
            </Field>
            <Field label={t("templates.defaultDescription")} htmlFor="tpl-desc">
              <Input id="tpl-desc" maxLength={500} value={form.description} onChange={(e) => setForm({ ...form, description: e.target.value })} />
            </Field>
          </div>

          <datalist id={listId}>
            {(accounts ?? []).filter((a) => a.isActive).map((a) => <option key={a.id} value={a.number}>{a.name}</option>)}
          </datalist>

          <h3 className="mb-2 mt-6 text-sm font-semibold">{t("templates.lines")}</h3>
          <DataTable>
            <thead>
              <tr>
                <Th className="w-10">#</Th>
                <Th className="min-w-52">{t("entry.account")}</Th>
                <Th className="w-32">{t("templates.side")}</Th>
                <Th className="w-44">{t("templates.amount")}</Th>
                <Th className="min-w-40">{t("entry.lineText")}</Th>
                <Th className="w-10"><span className="sr-only">{tc("actions")}</span></Th>
              </tr>
            </thead>
            <tbody>
              {lines.map((l, index) => {
                const account = byNumber.get(l.accountNumber);
                const unknown = l.accountNumber.length >= 3 && !!accounts && !account;
                return (
                  <tr key={l.key}>
                    <Td className="tabular-nums text-fg-muted">{index + 1}</Td>
                    <Td>
                      <Input list={listId} inputMode="numeric" required pattern="\d{3,9}" className="font-mono"
                        aria-label={`${t("entry.account")} ${index + 1}`} aria-invalid={unknown || undefined} value={l.accountNumber}
                        onChange={(e) => update(l.key, { accountNumber: e.target.value.replace(/\D/g, "").slice(0, 9) })} />
                      <p className={cn("mt-1 truncate text-xs", unknown ? "text-danger" : "text-fg-muted")}>
                        {unknown ? t("entry.unknownAccount") : account?.name ?? " "}
                      </p>
                    </Td>
                    <Td>
                      <Select aria-label={`${t("templates.side")} ${index + 1}`} value={l.side}
                        onChange={(e) => update(l.key, { side: e.target.value as Side })}>
                        <option value="debit">{t("entry.debit")}</option>
                        <option value="credit">{t("entry.credit")}</option>
                      </Select>
                    </Td>
                    <Td>
                      <Select aria-label={`${t("templates.amount")} ${index + 1}`} value={l.amount}
                        onChange={(e) => update(l.key, { amount: e.target.value as AmountKind })}>
                        {amountKinds.map((k) => (
                          <option key={k} value={k} disabled={!hasVat && (k === "base" || k === "vat")}>{t(`templates.amounts.${k}`)}</option>
                        ))}
                      </Select>
                    </Td>
                    <Td>
                      <Input aria-label={`${t("entry.lineText")} ${index + 1}`} maxLength={500} value={l.text}
                        onChange={(e) => update(l.key, { text: e.target.value })} />
                    </Td>
                    <Td>
                      <Button type="button" variant="ghost" size="sm" aria-label={t("entry.removeLine")} disabled={lines.length <= 2}
                        onClick={() => setLines((c) => c.filter((x) => x.key !== l.key))}>✕</Button>
                    </Td>
                  </tr>
                );
              })}
            </tbody>
            <tfoot>
              <tr>
                <Td colSpan={2}>
                  <Button type="button" variant="secondary" size="sm" disabled={lines.length >= 50}
                    onClick={() => setLines((c) => [...c, { key: nextKey++, accountNumber: "", side: "debit", amount: "manual", text: "" }])}>
                    + {t("entry.addLine")}
                  </Button>
                </Td>
                <Td colSpan={4} className={cn("text-sm", balance === "unbalanced" || vatLinesWithoutRate ? "text-danger" : balance === "balanced" ? "text-success" : "text-fg-muted")}>
                  {vatLinesWithoutRate ? t("templates.vatLinesNeedRate") : t(`templates.balance.${balance}`)}
                </Td>
              </tr>
            </tfoot>
          </DataTable>

          {save.error ? <Alert className="mt-4">{errorMessage(save.error)}</Alert> : null}

          <div className="mt-4 flex flex-wrap items-center justify-between gap-3">
            <label className="flex items-center gap-2 text-sm">
              <input type="checkbox" checked={form.isActive} onChange={(e) => setForm({ ...form, isActive: e.target.checked })} />
              {t("templates.active")}
            </label>
            <div className="flex gap-2">
              <Button type="button" variant="secondary" onClick={onDone}>{tc("cancel")}</Button>
              <Button type="submit" disabled={save.isPending || balance === "unbalanced" || vatLinesWithoutRate || vatInvalid}>{tc("save")}</Button>
            </div>
          </div>
        </form>
      </CardBody>
    </Card>
  );
}
