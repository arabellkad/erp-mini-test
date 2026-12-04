"use client";

import { useTranslations } from "next-intl";
import { Button, Card, CardBody, EmptyState, PageHeader } from "@erp/ui";
import { Link } from "@/i18n/navigation";
import { modules } from "@/modules";
import { useSession } from "@/components/session";

export default function HomePage() {
  const t = useTranslations();
  const session = useSession();
  const company = session.companies.find((c) => c.id === session.activeCompanyId);

  if (!company) {
    return (
      <EmptyState
        title={t("home.noCompany")}
        description={t("home.noCompanyHint")}
        action={<Link href="/companies/new"><Button>{t("shell.newCompany")}</Button></Link>}
      />
    );
  }

  return (
    <>
      <PageHeader title={company.name} description={[company.ico && `IČO ${company.ico}`, company.city].filter(Boolean).join(" · ")} />
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        {modules.map((m) => (
          <Card key={m.key}>
            <CardBody>
              <h2 className="mb-3 font-semibold">{t(`${m.key}.nav.module`)}</h2>
              <ul className="flex flex-col gap-1 text-sm">
                {m.items.map((item) => (
                  <li key={item.path}>
                    <Link className="text-accent hover:underline" href={item.path}>{t(`${m.key}.nav.${item.key}`)}</Link>
                  </li>
                ))}
              </ul>
            </CardBody>
          </Card>
        ))}
      </div>
    </>
  );
}
