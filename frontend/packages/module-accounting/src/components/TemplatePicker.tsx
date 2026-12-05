"use client";

import { useId, useState } from "react";
import Link from "next/link";
import { useLocale, useTranslations } from "next-intl";
import type { AppliedPostingTemplate } from "@erp/api-client";
import { parseAmount } from "@erp/i18n";
import { Alert, Button, Card, CardBody, Field, Input, Select } from "@erp/ui";
import { formatPercent } from "../pages/PostingTemplatesPage";
import { templateAgendas, useApplyPostingTemplate, useErrorMessage, usePostingTemplates, useVatRates, type TemplateAgenda } from "../api";
import { useAccounting } from "../context";

/**
 * Picks a predkontácia and applies it to a document amount. The resulting lines (with the VAT
 * split computed by the server) are handed to {@link onApply}, which replaces the entry's lines.
 * The VAT rate is the one of the template's kind valid on {@link date} (the entry's date, ISO); a
 * rate typed into the field overrides it for this document.
 */
export function TemplatePicker({ agenda, date, onApply }: {
  agenda?: TemplateAgenda;
  date?: string | null;
  onApply: (applied: AppliedPostingTemplate) => void;
}) {
  const t = useTranslations("accounting");
  const locale = useLocale();
  const errorMessage = useErrorMessage();
  const { href } = useAccounting();
  const { data: templates } = usePostingTemplates({ agenda });
  const apply = useApplyPostingTemplate();
  const { data: rates } = useVatRates(date || null);
  const id = useId();

  const [templateId, setTemplateId] = useState("");
  const [amount, setAmount] = useState("");
  const [includesVat, setIncludesVat] = useState(true);
  const [vatRate, setVatRate] = useState("");

  const template = templates?.find((x) => x.id === templateId);
  const hasVat = !!template && template.vatKind !== null;
  const resolvedRate = !template || template.vatKind === null
    ? null
    : template.vatKind === "custom" ? template.vatRate : rates?.find((r) => r.kind === template.vatKind)?.rate ?? null;
  const parsedAmount = parseAmount(amount);
  const overridden = vatRate.trim() !== "";
  const parsedRate = overridden ? parseAmount(vatRate) : null;
  const rateInvalid = overridden && (parsedRate === null || parsedRate < 0 || parsedRate > 100);
  const canApply = !!template && parsedAmount !== null && parsedAmount !== 0 && !apply.isPending && !rateInvalid;

  function choose(id: string) {
    setTemplateId(id);
    setVatRate("");
    apply.reset();
  }

  function run() {
    if (!canApply || !template) return;
    apply.mutate(
      {
        id: template.id,
        amount: parsedAmount!,
        amountIncludesVat: !hasVat || template.reverseCharge || includesVat,
        vatRate: hasVat && overridden ? parsedRate : null,
        date,
      },
      { onSuccess: onApply },
    );
  }

  if (templates && templates.length === 0) {
    return (
      <p className="mb-4 text-sm text-fg-muted">
        {t("templates.pickerEmpty")}{" "}
        <Link className="text-accent underline" href={href("/posting-templates")}>{t("templates.manage")}</Link>
      </p>
    );
  }

  return (
    <Card className="mb-4">
      <CardBody>
        <div className="flex flex-wrap items-end gap-3">
          <div className="min-w-64 flex-1">
            <Field label={t("templates.picker")} htmlFor={`${id}-tpl`}>
              <Select id={`${id}-tpl`} value={templateId} onChange={(e) => choose(e.target.value)}>
                <option value="">{t("templates.choose")}</option>
                {templateAgendas.map((a) => {
                  const items = (templates ?? []).filter((x) => x.agenda === a);
                  return items.length ? (
                    <optgroup key={a} label={t(`templates.agendas.${a}`)}>
                      {items.map((x) => <option key={x.id} value={x.id}>{x.code} – {x.name}</option>)}
                    </optgroup>
                  ) : null;
                })}
              </Select>
            </Field>
          </div>
          <div className="w-36">
            <Field label={t("templates.amountLabel")} htmlFor={`${id}-amount`}>
              <Input id={`${id}-amount`} inputMode="decimal" className="text-right tabular-nums" value={amount}
                aria-invalid={parsedAmount === null || undefined}
                onChange={(e) => setAmount(e.target.value)}
                onKeyDown={(e) => {
                  // Enter applies the template instead of posting the entry.
                  if (e.key === "Enter") {
                    e.preventDefault();
                    run();
                  }
                }} />
            </Field>
          </div>
          {template && hasVat ? (
            <>
              <div className="w-36">
                {template.reverseCharge ? (
                  <Field label={t("templates.amountIs")} htmlFor={`${id}-incl`}>
                    <Input id={`${id}-incl`} readOnly value={t("templates.reverseChargeBase")} title={t("templates.reverseCharge")} />
                  </Field>
                ) : (
                  <Field label={t("templates.amountIs")} htmlFor={`${id}-incl`}>
                    <Select id={`${id}-incl`} value={includesVat ? "incl" : "excl"} onChange={(e) => setIncludesVat(e.target.value === "incl")}>
                      <option value="incl">{t("templates.withVat")}</option>
                      <option value="excl">{t("templates.withoutVat")}</option>
                    </Select>
                  </Field>
                )}
              </div>
              <div className="w-28">
                <Field label={t("templates.vatRate")} htmlFor={`${id}-rate`}>
                  <Input id={`${id}-rate`} inputMode="decimal" className="text-right tabular-nums" value={vatRate}
                    placeholder={resolvedRate === null ? "" : formatPercent(resolvedRate, locale)}
                    aria-invalid={rateInvalid || undefined} title={t("templates.vatRateOverride")}
                    onChange={(e) => setVatRate(e.target.value)} />
                </Field>
              </div>
            </>
          ) : null}
          <Button type="button" variant="secondary" disabled={!canApply} onClick={run}>{t("templates.apply")}</Button>
        </div>
        <p className="mt-2 text-xs text-fg-muted">
          {t("templates.applyHint")}{" "}
          <Link className="underline" href={href("/posting-templates")}>{t("templates.manage")}</Link>
        </p>
        {apply.error ? <Alert className="mt-3">{errorMessage(apply.error)}</Alert> : null}
      </CardBody>
    </Card>
  );
}
