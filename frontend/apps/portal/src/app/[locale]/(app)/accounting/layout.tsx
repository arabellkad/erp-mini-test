"use client";

import { AccountingProvider } from "@erp/module-accounting";
import { EmptyState } from "@erp/ui";
import { useTranslations } from "next-intl";
import { useSession } from "@/components/session";

export default function AccountingLayout({ children }: { children: React.ReactNode }) {
  const t = useTranslations("home");
  const { activeCompanyId } = useSession();
  if (!activeCompanyId) return <EmptyState title={t("noCompany")} description={t("noCompanyHint")} />;
  return (
    <AccountingProvider key={activeCompanyId} companyId={activeCompanyId}>
      {children}
    </AccountingProvider>
  );
}
