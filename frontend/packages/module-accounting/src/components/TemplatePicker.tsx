"use client";

import { useId, useState } from "react";
import Link from "next/link";
import { useLocale, useTranslations } from "next-intl";
import type { AppliedPostingTemplate } from "@erp/api-client";
import { parseAmount } from "@erp/i18n";
import { Alert, Button, Card, CardBody, Field, Input, Select } from "@erp/ui";
import { templateAgendas, useApplyPostingTemplate, useErrorMessage, usePostingTemplates, type TemplateAgenda } from "../api";
import { useAccounting } from "../context";

const decimalText = (value: number, locale: string) => String(value).replace(".", locale === "en" ? "." : ",");

/**
 * Picks a predkontácia and applies it to a document amount. The resulting lines (with the VAT
 * split computed by the server) are handed to {@link onApply}, which replaces the entry's lines.
 */
export function TemplatePicker({ agenda, onApply }: { agenda?: TemplateAgenda; onApply: (applied: AppliedPostingTemplate) => void }) {
  const t = useTranslations("accounting");
  const locale = useLocale();
  const errorMessage = useErrorMessage();
  const { href } = useAccounting();
  const { data: templates } = usePostingTemplates({ agenda });
  const apply = useApplyPostingTemplate();
  const id = useId();

  const [templateId, setTemplateId] = useState("");
  const [amount, setAmount] = useState("");
  const [includesVat, setIncludesVat] = useState(true);
  const [vatRate, setVatRate] = useState("");

  const template = templates?.find((x) => x.id === templateId);
  const parsedAmount = parseAmount(amount);
  const parsedRate = vatRate.trim() === "" ? null : parseAmount(vatRate);
  const canApply = !!template && parsedAmount !== null && parsedAmount !== 0 && !apply.isPending &&
    (template.vatRate === null || (parsedRate !== null && parsedRate >= 0 && parsedRate <= 100));

  function choose(id: string) {
    setTemplateId(id);
    const chosen = templates?.find((x) => x.id === id);
    setVatRate(chosen?.vatRate === null || chosen?.vatRate === undefined ? "" : decimalText(chosen.vatRate, locale));
    apply.reset();
  }

  function run() {
    if (!canApply || !template) return;
    apply.mutate(
      { id: template.id, amount: parsedAmount!, amountIncludesVat: template.vatRate === null || includesVat, vatRate: template.vatRate === null ? null : parsedRate },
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
          {template && template.vatRate !== null ? (
            <>
              <div className="w-36">
                <Field label={t("templates.amountIs")} htmlFor={`${id}-incl`}>
                  <Select id={`${id}-incl`} value={includesVat ? "incl" : "excl"} onChange={(e) => setIncludesVat(e.target.value === "incl")}>
                    <option value="incl">{t("templates.withVat")}</option>
                    <option value="excl">{t("templates.withoutVat")}</option>
                  </Select>
                </Field>
              </div>
              <div className="w-28">
                <Field label={t("templates.vatRate")} htmlFor={`${id}-rate`}>
                  <Input id={`${id}-rate`} inputMode="decimal" className="text-right tabular-nums" value={vatRate}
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
