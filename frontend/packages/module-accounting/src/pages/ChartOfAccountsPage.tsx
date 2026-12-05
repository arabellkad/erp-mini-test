"use client";

import { useMemo, useState } from "react";
import { useTranslations } from "next-intl";
import type { Account } from "@erp/api-client";
import {
  Alert, Badge, Button, Card, CardBody, ConfirmButton, DataTable, EmptyState, Field, Input, PageHeader, Select, Spinner, Td, Th, cn,
} from "@erp/ui";
import type { ChartRules } from "@erp/api-client";
import { useAccounts, useChartRules, useCreateAccount, useDeleteAccount, useErrorMessage, useUpdateAccount } from "../api";
import { FiscalYearSelect, useAccounting } from "../context";

export function ChartOfAccountsPage() {
  const t = useTranslations("accounting");
  const tc = useTranslations("common");
  const { year } = useAccounting();
  const [accountClass, setAccountClass] = useState<number | "all">("all");
  const [search, setSearch] = useState("");
  const [showInactive, setShowInactive] = useState(false);
  const { data: accounts, isLoading } = useAccounts(year?.id, true);
  const { data: rules } = useChartRules();
  // Only the classes the country's chart allows (SK, CZ: 0–7; 8 and 9 are internal accounting).
  const classes = rules?.allowedClasses ?? [];
  const readOnly = year?.status === "closed";

  const visible = useMemo(() => {
    const q = search.trim().toLowerCase();
    return (accounts ?? []).filter(
      (a) =>
        (showInactive || a.isActive) &&
        (accountClass === "all" || a.accountClass === accountClass) &&
        (!q || a.number.startsWith(q) || a.name.toLowerCase().includes(q)),
    );
  }, [accounts, accountClass, search, showInactive]);

  return (
    <>
      <PageHeader title={t("chart.title")} description={t("chart.description")} actions={<FiscalYearSelect />} />
      {!year ? <EmptyState title={t("fiscalYear.empty")} /> : null}
      {year && !readOnly && rules ? <NewAccountForm yearId={year.id} accounts={accounts ?? []} rules={rules} /> : null}

      {year ? (
        <>
          <div className="mb-4 flex flex-wrap items-center gap-2">
            <div className="flex flex-wrap gap-1" role="tablist" aria-label={t("chart.class")}>
              {(["all", ...classes] as const).map((c) => (
                <button
                  key={c}
                  role="tab"
                  aria-selected={accountClass === c}
                  onClick={() => setAccountClass(c)}
                  className={cn(
                    "rounded-md px-3 py-1.5 text-sm",
                    accountClass === c ? "bg-accent text-accent-fg" : "bg-surface border border-line hover:bg-muted",
                  )}
                >
                  {c === "all" ? t("chart.allClasses") : c}
                </button>
              ))}
            </div>
            <Input className="max-w-xs" placeholder={t("chart.search")} value={search} onChange={(e) => setSearch(e.target.value)} />
            <label className="flex items-center gap-2 text-sm text-fg-muted">
              <input type="checkbox" checked={showInactive} onChange={(e) => setShowInactive(e.target.checked)} />
              {t("chart.showInactive")}
            </label>
          </div>
          {accountClass !== "all" ? <p className="mb-3 text-sm text-fg-muted">{t(`chart.classes.${accountClass}`)}</p> : null}

          {isLoading ? <Spinner label={tc("loading")} /> : (
            <DataTable>
              <thead>
                <tr>
                  <Th>{t("account.number")}</Th>
                  <Th>{t("account.name")}</Th>
                  <Th>{t("account.type")}</Th>
                  <Th>{t("account.tax")}</Th>
                  <Th>{t("account.status")}</Th>
                  {!readOnly ? <Th><span className="sr-only">{tc("actions")}</span></Th> : null}
                </tr>
              </thead>
              <tbody>
                {visible.map((a) => <AccountRow key={a.id} account={a} yearId={year.id} readOnly={readOnly} />)}
                {visible.length === 0 ? (
                  <tr><Td colSpan={6} className="text-center text-fg-muted">{tc("noData")}</Td></tr>
                ) : null}
              </tbody>
            </DataTable>
          )}
        </>
      ) : null}
    </>
  );
}

function AccountRow({ account: a, yearId, readOnly }: { account: Account; yearId: string; readOnly: boolean }) {
  const t = useTranslations("accounting");
  const tc = useTranslations("common");
  const errorMessage = useErrorMessage();
  const update = useUpdateAccount(yearId);
  const remove = useDeleteAccount(yearId);
  const error = update.error ?? remove.error;

  return (
    <tr className={cn(!a.isActive && "opacity-60")}>
      <Td className={cn("font-mono tabular-nums", a.isSynthetic ? "font-semibold" : "pl-8")}>{a.number}</Td>
      <Td>
        {a.name}
        {error ? <p className="mt-1 text-xs text-danger">{errorMessage(error)}</p> : null}
      </Td>
      <Td className="whitespace-nowrap">{t(`account.types.${a.type}`)}</Td>
      <Td>{a.taxRelevant === null ? "" : a.taxRelevant ? t("account.taxable") : t("account.nonTaxable")}</Td>
      <Td>
        {!a.isActive ? <Badge>{t("account.inactive")}</Badge> : !a.isPostable ? <Badge tone="info">{t("account.hasAnalytics")}</Badge> : null}
      </Td>
      {!readOnly ? (
        <Td className="whitespace-nowrap text-right">
          <Button
            variant="ghost"
            size="sm"
            disabled={update.isPending}
            onClick={() => update.mutate({ id: a.id, names: a.names, taxRelevant: a.taxRelevant ?? null, isActive: !a.isActive })}
          >
            {a.isActive ? t("account.deactivate") : t("account.activate")}
          </Button>
          {!a.isSynthetic ? (
            <ConfirmButton label={tc("delete")} confirmLabel={tc("confirm")} cancelLabel={tc("cancel")} onConfirm={() => remove.mutate(a.id)} />
          ) : null}
        </Td>
      ) : null}
    </tr>
  );
}

function NewAccountForm({ yearId, accounts, rules }: { yearId: string; accounts: Account[]; rules: ChartRules }) {
  const t = useTranslations("accounting");
  const tc = useTranslations("common");
  const errorMessage = useErrorMessage();
  const create = useCreateAccount(yearId);
  const empty = { number: "", sk: "", en: "", type: "", taxRelevant: "true" };
  const [form, setForm] = useState(empty);

  const synthetic = accounts.find((a) => a.number === form.number.slice(0, 3));
  const classAllowed = form.number === "" || rules.allowedClasses.includes(Number(form.number[0]));
  // The company's chart holds every synthetic account of the official chart, so with "chartOnly" a
  // missing 3-digit number is never allowed; with "withinChartGroups" its group must exist.
  const isNewSynthetic = form.number.length === 3 && !synthetic;
  const groupExists = accounts.some((a) => a.isSynthetic && a.number.startsWith(form.number.slice(0, 2)));
  const numberError = !classAllowed
    ? t("chart.classNotAllowed", { class: form.number.charAt(0) })
    : isNewSynthetic && rules.syntheticAccounts === "chartOnly"
      ? t("chart.syntheticNotInChart")
      : isNewSynthetic && !groupExists
        ? t("chart.groupNotInChart", { group: form.number.slice(0, 2) })
        : form.number.length > 3 && !synthetic
          ? t("chart.syntheticMissing", { synthetic: form.number.slice(0, 3) })
          : undefined;
  const isCustomSynthetic = isNewSynthetic && !numberError;
  const type = isCustomSynthetic ? form.type : synthetic?.type;
  const isResult = type === "expense" || type === "revenue";

  return (
    <Card className="mb-6">
      <CardBody>
        <h2 className="mb-1 font-semibold">{t("chart.newAccount")}</h2>
        <p className="mb-4 text-sm text-fg-muted">
          {rules.syntheticAccounts === "chartOnly" ? t("chart.newAccountHint") : t("chart.newAccountHintGroups")}
        </p>
        <form
          className="grid gap-4 sm:grid-cols-2 lg:grid-cols-[8rem_1fr_1fr_10rem_10rem_auto] lg:items-end"
          onSubmit={(e) => {
            e.preventDefault();
            const names: Record<string, string> = { sk: form.sk };
            if (form.en.trim()) names.en = form.en;
            create.mutate(
              { number: form.number, names, type: isCustomSynthetic ? form.type : null, taxRelevant: isResult ? form.taxRelevant === "true" : null },
              { onSuccess: () => setForm(empty) },
            );
          }}
        >
          <Field label={t("account.number")} htmlFor="acc-number" error={numberError}
            hint={synthetic ? `${synthetic.number} ${synthetic.name}` : undefined}>
            <Input id="acc-number" inputMode="numeric" pattern="\d{3,9}" required value={form.number} aria-invalid={!!numberError || undefined}
              onChange={(e) => setForm({ ...form, number: e.target.value.replace(/\D/g, "").slice(0, 9) })} />
          </Field>
          <Field label={`${t("account.name")} (SK)`} htmlFor="acc-sk">
            <Input id="acc-sk" required value={form.sk} onChange={(e) => setForm({ ...form, sk: e.target.value })} />
          </Field>
          <Field label={`${t("account.name")} (EN)`} htmlFor="acc-en">
            <Input id="acc-en" value={form.en} onChange={(e) => setForm({ ...form, en: e.target.value })} />
          </Field>
          <Field label={t("account.type")} htmlFor="acc-type">
            <Select id="acc-type" disabled={!isCustomSynthetic} required={isCustomSynthetic} value={isCustomSynthetic ? form.type : type ?? ""}
              onChange={(e) => setForm({ ...form, type: e.target.value })}>
              <option value="">—</option>
              {["asset", "liability", "expense", "revenue", "closing", "offBalance"].map((v) => (
                <option key={v} value={v}>{t(`account.types.${v}`)}</option>
              ))}
            </Select>
          </Field>
          <Field label={t("account.tax")} htmlFor="acc-tax">
            <Select id="acc-tax" disabled={!isResult} value={form.taxRelevant} onChange={(e) => setForm({ ...form, taxRelevant: e.target.value })}>
              <option value="true">{t("account.taxable")}</option>
              <option value="false">{t("account.nonTaxable")}</option>
            </Select>
          </Field>
          <Button type="submit" disabled={create.isPending || !!numberError}>{tc("create")}</Button>
        </form>
        {create.error ? <Alert className="mt-4">{errorMessage(create.error)}</Alert> : null}
      </CardBody>
    </Card>
  );
}
