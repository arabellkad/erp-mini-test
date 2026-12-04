"use client";

import { useState } from "react";
import { useLocale, useTranslations } from "next-intl";
import { useMutation } from "@tanstack/react-query";
import { createErpClient } from "@erp/api-client";
import { useErrorMessage } from "@erp/module-accounting";
import { Alert, Button, Card, CardBody, Field, Input, PageHeader } from "@erp/ui";
import { useRouter } from "@/i18n/navigation";
import { useSessionActions } from "@/components/session";

const fields = ["name", "ico", "dic", "icDph", "street", "city", "postalCode"] as const;

export default function NewCompanyPage() {
  const t = useTranslations("company");
  const tc = useTranslations("common");
  const locale = useLocale();
  const router = useRouter();
  const errorMessage = useErrorMessage();
  const actions = useSessionActions();
  const [form, setForm] = useState<Record<(typeof fields)[number], string>>(
    { name: "", ico: "", dic: "", icDph: "", street: "", city: "", postalCode: "" },
  );

  const create = useMutation({
    mutationFn: async () => {
      const client = createErpClient("/api/erp", locale);
      const blank = (v: string) => (v.trim() ? v.trim() : null);
      const company = (await client.POST("/api/companies", {
        body: {
          name: form.name,
          ico: blank(form.ico), dic: blank(form.dic), icDph: blank(form.icDph),
          street: blank(form.street), city: blank(form.city), postalCode: blank(form.postalCode), country: "SK",
        },
      })).data!;
      await actions.refresh();
      await actions.selectCompany(company.id);
      return company;
    },
    onSuccess: () => router.push("/accounting/fiscal-years"),
  });

  return (
    <>
      <PageHeader title={t("newTitle")} description={t("newDescription")} />
      <Card className="max-w-2xl">
        <CardBody>
          <form className="grid gap-4 sm:grid-cols-2" onSubmit={(e) => { e.preventDefault(); create.mutate(); }}>
            {fields.map((f) => (
              <div key={f} className={f === "name" || f === "street" ? "sm:col-span-2" : undefined}>
                <Field label={t(`fields.${f}`)} htmlFor={`c-${f}`}>
                  <Input id={`c-${f}`} required={f === "name"} value={form[f]} onChange={(e) => setForm({ ...form, [f]: e.target.value })} />
                </Field>
              </div>
            ))}
            {create.error ? <Alert className="sm:col-span-2">{errorMessage(create.error)}</Alert> : null}
            <div className="sm:col-span-2">
              <Button type="submit" disabled={create.isPending}>{tc("create")}</Button>
            </div>
          </form>
        </CardBody>
      </Card>
    </>
  );
}
