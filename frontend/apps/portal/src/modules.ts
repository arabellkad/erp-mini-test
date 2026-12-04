import { accountingNavigation } from "@erp/module-accounting";

/**
 * Modules enabled in this portal. A new module (inventory, payroll, HR, DMS, …) adds its
 * navigation here, its messages in src/i18n/request.ts and its pages under app/[locale]/(app).
 */
export const modules = [
  { key: "accounting", items: accountingNavigation },
] as const;
