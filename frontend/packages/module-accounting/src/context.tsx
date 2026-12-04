"use client";

import { createContext, useContext, useMemo, useState, type ReactNode } from "react";
import { useLocale, useTranslations } from "next-intl";
import type { FiscalYear } from "@erp/api-client";
import { Select } from "@erp/ui";
import { useFiscalYears } from "./api";

interface AccountingContextValue {
  years: FiscalYear[];
  year: FiscalYear | undefined;
  setYearId: (id: string) => void;
  isLoading: boolean;
  /** Link inside the module, e.g. href("/journal") → /sk/accounting/journal. */
  href: (path: string) => string;
}

const AccountingContext = createContext<AccountingContextValue | null>(null);

const storageKey = (companyId: string) => `erp.accounting.fiscalYear.${companyId}`;

function readStored(companyId: string): string | null {
  try {
    return window.localStorage.getItem(storageKey(companyId));
  } catch {
    return null;
  }
}

function writeStored(companyId: string, id: string) {
  try {
    window.localStorage.setItem(storageKey(companyId), id);
  } catch {
    // storage unavailable: the selection just isn't remembered
  }
}

/**
 * Shared state of the accounting screens: the selected fiscal year (remembered per company).
 * Defaults to the open year containing today, else the latest year.
 */
export function AccountingProvider({ companyId, children }: { companyId: string; children: ReactNode }) {
  const locale = useLocale();
  const { data: years = [], isLoading } = useFiscalYears();
  // The provider is keyed by company, so the stored choice is read once per company.
  const [yearId, setYearIdState] = useState<string | null>(() =>
    typeof window === "undefined" ? null : readStored(companyId),
  );

  const year = useMemo(() => {
    const stored = years.find((y) => y.id === yearId);
    if (stored) return stored;
    const today = new Date().toISOString().slice(0, 10);
    return years.find((y) => y.startDate <= today && y.endDate >= today) ?? years[0];
  }, [years, yearId]);

  const value = useMemo<AccountingContextValue>(
    () => ({
      years,
      year,
      isLoading,
      setYearId: (id) => {
        writeStored(companyId, id);
        setYearIdState(id);
      },
      href: (path) => `/${locale}/accounting${path}`,
    }),
    [years, year, isLoading, companyId, locale],
  );

  return <AccountingContext.Provider value={value}>{children}</AccountingContext.Provider>;
}

export function useAccounting(): AccountingContextValue {
  const value = useContext(AccountingContext);
  if (!value) throw new Error("useAccounting must be used inside <AccountingProvider>.");
  return value;
}

export function FiscalYearSelect() {
  const t = useTranslations("accounting");
  const { years, year, setYearId } = useAccounting();
  if (years.length === 0) return null;
  return (
    <label className="flex items-center gap-2 text-sm">
      <span className="text-fg-muted whitespace-nowrap">{t("fiscalYear.label")}</span>
      <Select className="w-auto" value={year?.id ?? ""} onChange={(e) => setYearId(e.target.value)}>
        {years.map((y) => (
          <option key={y.id} value={y.id}>
            {y.code}
            {y.status === "closed" ? ` (${t("fiscalYear.status.closed")})` : ""}
          </option>
        ))}
      </Select>
    </label>
  );
}
