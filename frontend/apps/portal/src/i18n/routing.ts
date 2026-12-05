import { defineRouting } from "next-intl/routing";
import { instanceLocales } from "@erp/i18n";

/**
 * The instance's country (ADR 0005), inlined at build time so client components such as the
 * language switcher know the locales. It must match the API's `Erp:Country`; `instrumentation.ts`
 * checks that when the server starts.
 */
export const instanceCountry = (process.env.NEXT_PUBLIC_ERP_COUNTRY || "SK").toUpperCase();

const { locales, defaultLocale } = instanceLocales(instanceCountry);

export const routing = defineRouting({
  locales,
  defaultLocale,
  localePrefix: "always",
});
