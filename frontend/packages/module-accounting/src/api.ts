"use client";

import { useMemo } from "react";
import { useLocale, useTranslations } from "next-intl";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  ApiError,
  createErpClient,
  type JournalEntryRequest,
  type PostingTemplateRequest,
} from "@erp/api-client";

export function useErpClient() {
  const locale = useLocale();
  return useMemo(() => createErpClient("/api/erp", locale), [locale]);
}

/** Translates an API error by its stable code, falling back to the server's message. */
export function useErrorMessage() {
  const t = useTranslations();
  return (error: unknown): string => {
    if (error instanceof ApiError) {
      const key = `errors.${error.code}`;
      // Details (e.g. lastNumber) fill the message's placeholders; only plain values are passed.
      const values = Object.fromEntries(Object.entries(error.details ?? {})
        .filter(([, v]) => typeof v === "string" || typeof v === "number")) as Record<string, string | number>;
      if (t.has(key)) return t(key, values);
      return error.message || t("errors.generic");
    }
    if (error instanceof TypeError) return t("errors.network");
    return t("errors.generic");
  };
}

const keys = {
  years: ["accounting", "fiscal-years"] as const,
  accounts: (yearId: string) => ["accounting", "accounts", yearId] as const,
  series: (yearId: string) => ["accounting", "number-series", yearId] as const,
  templates: ["accounting", "posting-templates"] as const,
  journal: ["accounting", "journal"] as const,
  entry: (id: string) => ["accounting", "journal", id] as const,
  reports: ["accounting", "reports"] as const,
  closing: (yearId: string) => ["accounting", "closing", yearId] as const,
};

// ---------- Fiscal years ----------

export function useFiscalYears() {
  const client = useErpClient();
  return useQuery({
    queryKey: keys.years,
    queryFn: async () => (await client.GET("/api/accounting/fiscal-years")).data!,
  });
}

export function useCreateFiscalYear() {
  const client = useErpClient();
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (body: { startDate: string; endDate: string; code?: string | null }) =>
      (await client.POST("/api/accounting/fiscal-years", { body: { ...body, code: body.code ?? null, copyChartFromFiscalYearId: null } })).data!,
    onSuccess: () => qc.invalidateQueries({ queryKey: keys.years }),
  });
}

export function useSetPeriodLock() {
  const client = useErpClient();
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async ({ yearId, period, locked }: { yearId: string; period: number; locked: boolean }) => {
      const params = { path: { id: yearId, period } };
      return locked
        ? (await client.POST("/api/accounting/fiscal-years/{id}/periods/{period}/lock", { params })).data!
        : (await client.POST("/api/accounting/fiscal-years/{id}/periods/{period}/unlock", { params })).data!;
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: keys.years }),
  });
}

// ---------- Chart of accounts ----------

export function useAccounts(yearId: string | undefined, includeInactive = false) {
  const client = useErpClient();
  return useQuery({
    queryKey: [...keys.accounts(yearId ?? ""), includeInactive],
    enabled: !!yearId,
    queryFn: async () =>
      (await client.GET("/api/accounting/fiscal-years/{id}/accounts", {
        params: { path: { id: yearId! }, query: { includeInactive } },
      })).data!,
  });
}

export function useCreateAccount(yearId: string) {
  const client = useErpClient();
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (body: { number: string; names: Record<string, string>; type?: string | null; taxRelevant?: boolean | null }) =>
      (await client.POST("/api/accounting/fiscal-years/{id}/accounts", {
        params: { path: { id: yearId } },
        body: { ...body, type: body.type ?? null, taxRelevant: body.taxRelevant ?? null },
      })).data!,
    onSuccess: () => qc.invalidateQueries({ queryKey: keys.accounts(yearId) }),
  });
}

export function useUpdateAccount(yearId: string) {
  const client = useErpClient();
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async ({ id, ...body }: { id: string; names: Record<string, string>; taxRelevant: boolean | null; isActive: boolean }) =>
      (await client.PUT("/api/accounting/accounts/{id}", { params: { path: { id } }, body })).data!,
    onSuccess: () => qc.invalidateQueries({ queryKey: keys.accounts(yearId) }),
  });
}

export function useDeleteAccount(yearId: string) {
  const client = useErpClient();
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (id: string) => {
      await client.DELETE("/api/accounting/accounts/{id}", { params: { path: { id } } });
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: keys.accounts(yearId) }),
  });
}

export function useNumberSeries(yearId: string | undefined) {
  const client = useErpClient();
  return useQuery({
    queryKey: keys.series(yearId ?? ""),
    enabled: !!yearId,
    queryFn: async () =>
      (await client.GET("/api/accounting/fiscal-years/{id}/number-series", { params: { path: { id: yearId! } } })).data!,
  });
}

// ---------- Posting templates (predkontácie) ----------

export type TemplateAgenda = "general" | "purchaseInvoice" | "salesInvoice" | "bank" | "cash";
export const templateAgendas: readonly TemplateAgenda[] = ["general", "purchaseInvoice", "salesInvoice", "bank", "cash"];

export function usePostingTemplates(opts: { agenda?: TemplateAgenda; includeInactive?: boolean } = {}) {
  const client = useErpClient();
  return useQuery({
    queryKey: [...keys.templates, opts.agenda ?? "all", opts.includeInactive ?? false],
    queryFn: async () =>
      (await client.GET("/api/accounting/posting-templates", {
        params: { query: { agenda: opts.agenda, includeInactive: opts.includeInactive } },
      })).data!,
  });
}

export function useSavePostingTemplate() {
  const client = useErpClient();
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async ({ id, body }: { id?: string; body: PostingTemplateRequest }) =>
      id
        ? (await client.PUT("/api/accounting/posting-templates/{id}", { params: { path: { id } }, body })).data!
        : (await client.POST("/api/accounting/posting-templates", { body })).data!,
    onSuccess: () => qc.invalidateQueries({ queryKey: keys.templates }),
  });
}

export function useDeletePostingTemplate() {
  const client = useErpClient();
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (id: string) => {
      await client.DELETE("/api/accounting/posting-templates/{id}", { params: { path: { id } } });
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: keys.templates }),
  });
}

export function useAddStandardTemplates() {
  const client = useErpClient();
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async () => (await client.POST("/api/accounting/posting-templates/standard")).data!,
    onSuccess: () => qc.invalidateQueries({ queryKey: keys.templates }),
  });
}

export function useApplyPostingTemplate() {
  const client = useErpClient();
  return useMutation({
    mutationFn: async ({ id, amount, amountIncludesVat, vatRate, date }:
      { id: string; amount: number; amountIncludesVat: boolean; vatRate: number | null; date?: string | null }) =>
      (await client.POST("/api/accounting/posting-templates/{id}/apply", {
        params: { path: { id } },
        body: { amount, amountIncludesVat, vatRate, date: date || null },
      })).data!,
  });
}

/** The country's rules for the chart of accounts (allowed classes, own synthetic accounts). */
export function useChartRules() {
  const client = useErpClient();
  return useQuery({
    queryKey: ["accounting", "chart-rules"],
    queryFn: async () => (await client.GET("/api/accounting/chart-rules")).data!,
    staleTime: Infinity,
  });
}

export type VatKind = "standard" | "reduced" | "secondReduced" | "zero" | "custom";
export const vatKinds: readonly VatKind[] = ["standard", "reduced", "secondReduced", "zero", "custom"];

/** The country's VAT rates valid on <paramref name="date"/> (default: today). */
export function useVatRates(date?: string | null) {
  const client = useErpClient();
  return useQuery({
    queryKey: ["accounting", "vat-rates", date ?? "today"],
    queryFn: async () =>
      (await client.GET("/api/accounting/vat-rates", {
        params: { query: { date: date ?? new Date().toISOString().slice(0, 10) } },
      })).data!,
    staleTime: Infinity,
  });
}

// ---------- Journal ----------

export interface JournalFilter {
  fiscalYearId?: string;
  status?: string;
  documentType?: string;
  search?: string;
  page?: number;
}

export function useJournalEntries(filter: JournalFilter) {
  const client = useErpClient();
  return useQuery({
    queryKey: [...keys.journal, "list", filter],
    enabled: !!filter.fiscalYearId,
    placeholderData: (previous) => previous,
    queryFn: async () =>
      (await client.GET("/api/accounting/journal-entries", {
        params: {
          query: {
            FiscalYearId: filter.fiscalYearId,
            Status: filter.status || undefined,
            DocumentType: filter.documentType || undefined,
            Search: filter.search || undefined,
            Page: filter.page ?? 1,
            PageSize: 50,
          },
        },
      })).data!,
  });
}

export function useJournalEntry(id: string | undefined) {
  const client = useErpClient();
  return useQuery({
    queryKey: keys.entry(id ?? ""),
    enabled: !!id,
    queryFn: async () => (await client.GET("/api/accounting/journal-entries/{id}", { params: { path: { id: id! } } })).data!,
  });
}

function useJournalMutation<TArgs, TResult>(fn: (args: TArgs) => Promise<TResult>) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: fn,
    onSuccess: () => {
      void qc.invalidateQueries({ queryKey: keys.journal });
      void qc.invalidateQueries({ queryKey: keys.reports });
      void qc.invalidateQueries({ queryKey: ["accounting", "closing"] });
      void qc.invalidateQueries({ queryKey: ["accounting", "number-series"] });
    },
  });
}

export function useSaveDraft() {
  const client = useErpClient();
  return useJournalMutation(async ({ id, body }: { id?: string; body: JournalEntryRequest }) =>
    id
      ? (await client.PUT("/api/accounting/journal-entries/{id}", { params: { path: { id } }, body })).data!
      : (await client.POST("/api/accounting/journal-entries", { body })).data!,
  );
}

export function usePostEntry() {
  const client = useErpClient();
  return useJournalMutation(async (id: string) =>
    (await client.POST("/api/accounting/journal-entries/{id}/post", { params: { path: { id } } })).data!,
  );
}

export function useReverseEntry() {
  const client = useErpClient();
  return useJournalMutation(async ({ id, accountingDate, description }: { id: string; accountingDate?: string; description?: string }) =>
    (await client.POST("/api/accounting/journal-entries/{id}/reverse", {
      params: { path: { id } },
      body: { accountingDate: accountingDate || null, description: description || null },
    })).data!,
  );
}

export function useDeleteDraft() {
  const client = useErpClient();
  return useJournalMutation(async (id: string) => {
    await client.DELETE("/api/accounting/journal-entries/{id}", { params: { path: { id } } });
  });
}

// ---------- Reports ----------

export function useTrialBalance(q: { fiscalYearId?: string; fromPeriod: number; toPeriod: number; level: string; includeClosing: boolean }) {
  const client = useErpClient();
  return useQuery({
    queryKey: [...keys.reports, "trial-balance", q],
    enabled: !!q.fiscalYearId,
    queryFn: async () =>
      (await client.GET("/api/accounting/reports/trial-balance", {
        params: {
          query: {
            FiscalYearId: q.fiscalYearId!,
            FromPeriod: q.fromPeriod,
            ToPeriod: q.toPeriod,
            Level: q.level,
            IncludeClosing: q.includeClosing,
          },
        },
      })).data!,
  });
}

export function useGeneralLedger(q: { fiscalYearId?: string; fromPeriod: number; toPeriod: number; includeClosing: boolean }) {
  const client = useErpClient();
  return useQuery({
    queryKey: [...keys.reports, "general-ledger", q],
    enabled: !!q.fiscalYearId,
    queryFn: async () =>
      (await client.GET("/api/accounting/reports/general-ledger", {
        params: { query: { fiscalYearId: q.fiscalYearId!, fromPeriod: q.fromPeriod, toPeriod: q.toPeriod, includeClosing: q.includeClosing } },
      })).data!,
  });
}

export function useAccountCard(q: { fiscalYearId?: string; accountNumber: string; from?: string; to?: string }) {
  const client = useErpClient();
  return useQuery({
    queryKey: [...keys.reports, "account-card", q],
    enabled: !!q.fiscalYearId && /^\d{3,9}$/.test(q.accountNumber),
    queryFn: async () =>
      (await client.GET("/api/accounting/reports/account-card", {
        params: { query: { fiscalYearId: q.fiscalYearId!, accountNumber: q.accountNumber, from: q.from || undefined, to: q.to || undefined } },
      })).data!,
  });
}

export function useJournalReport(q: { fiscalYearId?: string; from?: string; to?: string }) {
  const client = useErpClient();
  return useQuery({
    queryKey: [...keys.reports, "journal", q],
    enabled: !!q.fiscalYearId,
    queryFn: async () =>
      (await client.GET("/api/accounting/reports/journal", {
        params: { query: { fiscalYearId: q.fiscalYearId!, from: q.from || undefined, to: q.to || undefined } },
      })).data!,
  });
}

// ---------- Year closing ----------

export function useClosingPreview(yearId: string | undefined, enabled: boolean) {
  const client = useErpClient();
  return useQuery({
    queryKey: keys.closing(yearId ?? ""),
    enabled: !!yearId && enabled,
    queryFn: async () =>
      (await client.GET("/api/accounting/fiscal-years/{id}/closing/preview", { params: { path: { id: yearId! } } })).data!,
  });
}

export function useCloseYear() {
  const client = useErpClient();
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (yearId: string) =>
      (await client.POST("/api/accounting/fiscal-years/{id}/close", { params: { path: { id: yearId } } })).data!,
    onSuccess: () => qc.invalidateQueries({ queryKey: ["accounting"] }),
  });
}

export function useReopenYear() {
  const client = useErpClient();
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (yearId: string) =>
      (await client.POST("/api/accounting/fiscal-years/{id}/reopen", { params: { path: { id: yearId } } })).data!,
    onSuccess: () => qc.invalidateQueries({ queryKey: ["accounting"] }),
  });
}
