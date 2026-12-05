import createClient, { type Middleware } from "openapi-fetch";
import type { components, paths } from "./schema";

export type { components, paths };
type Schemas = components["schemas"];

// Accounting
export type FiscalYear = Schemas["FiscalYearDto"];
export type AccountingPeriod = Schemas["AccountingPeriodDto"];
export type Account = Schemas["AccountDto"];
export type NumberSeries = Schemas["NumberSeriesDto"];
export type JournalEntry = Schemas["JournalEntryDto"];
export type JournalEntrySummary = Schemas["JournalEntrySummaryDto"];
export type JournalEntryRequest = Schemas["JournalEntryRequest"];
export type JournalLineRequest = Schemas["JournalLineRequest"];
export type TrialBalance = Schemas["TrialBalanceDto"];
export type TrialBalanceRow = Schemas["TrialBalanceRow"];
export type GeneralLedger = Schemas["GeneralLedgerDto"];
export type AccountCard = Schemas["AccountCardDto"];
export type JournalReport = Schemas["JournalReportDto"];
export type YearClosingPreview = Schemas["YearClosingPreviewDto"];
export type YearClosingResult = Schemas["YearClosingResultDto"];
export type PostingTemplate = Schemas["PostingTemplateDto"];
export type PostingTemplateLine = Schemas["PostingTemplateLineDto"];
export type PostingTemplateRequest = Schemas["PostingTemplateRequest"];
export type AppliedPostingTemplate = Schemas["AppliedPostingTemplateDto"];
export type VatRate = Schemas["VatRateDto"];
export type ChartRules = Schemas["ChartRulesDto"];
export type Instance = Schemas["InstanceDto"];
// Platform
export type Company = Schemas["CompanyDto"];
export type CompanyRequest = Schemas["CompanyRequest"];
export type MeResponse = Schemas["MeResponse"];

/** An error returned by the API as RFC 7807 problem details with a stable `code`. */
export class ApiError extends Error {
  constructor(
    public readonly status: number,
    public readonly code: string,
    message: string,
    public readonly details?: Record<string, unknown>,
    public readonly fieldErrors?: Record<string, string[]>,
  ) {
    super(message);
    this.name = "ApiError";
  }
}

const throwOnError: Middleware = {
  async onResponse({ response }) {
    if (response.ok) return undefined;
    let body: Record<string, unknown> = {};
    try {
      body = await response.clone().json();
    } catch {
      // not JSON
    }
    throw new ApiError(
      response.status,
      typeof body.code === "string" ? body.code : `http.${response.status}`,
      typeof body.title === "string" ? body.title : response.statusText,
      body.details as Record<string, unknown> | undefined,
      body.errors as Record<string, string[]> | undefined,
    );
  },
};

/**
 * Typed client for the ERP API. In the browser it talks to the portal's BFF proxy
 * (`/api/erp`), which adds the access token and the active company.
 */
export function createErpClient(baseUrl = "/api/erp", locale?: string) {
  const client = createClient<paths>({
    baseUrl,
    headers: locale ? { "Accept-Language": locale } : undefined,
    // The generated paths already start with /api; the proxy maps /api/erp/api/... to the API.
  });
  client.use(throwOnError);
  return client;
}

export type ErpClient = ReturnType<typeof createErpClient>;
