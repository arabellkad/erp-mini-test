/**
 * Languages of the platform. To add Czech, Polish or Hungarian: move the code from
 * `plannedLocales` to `locales` and add `<code>.json` message files to every package's
 * `messages/` folder (and the account names to the chart-of-accounts seed).
 */
export const locales = ["sk", "en"] as const;
export const plannedLocales = ["cs", "pl", "hu"] as const;
export const defaultLocale = "sk" satisfies Locale;

export type Locale = (typeof locales)[number];

export const localeNames: Record<Locale | (typeof plannedLocales)[number], string> = {
  sk: "Slovenčina",
  en: "English",
  cs: "Čeština",
  pl: "Polski",
  hu: "Magyar",
};

export function isLocale(value: string | undefined): value is Locale {
  return !!value && (locales as readonly string[]).includes(value);
}

/** Amount with two decimals and grouping in the locale's style (1 234,50 in Slovak). */
export function formatAmount(value: number, locale: string): string {
  return new Intl.NumberFormat(locale, { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(value);
}

/** Amount for tables: blank instead of 0,00 keeps the debit/credit columns readable. */
export function formatAmountOrBlank(value: number, locale: string): string {
  return value === 0 ? "" : formatAmount(value, locale);
}

/** An ISO date (yyyy-mm-dd) shown in the locale's short format. */
export function formatDate(isoDate: string, locale: string): string {
  const [y, m, d] = isoDate.split("-").map(Number);
  return new Intl.DateTimeFormat(locale, { day: "numeric", month: "numeric", year: "numeric" }).format(
    new Date(Date.UTC(y!, m! - 1, d!)),
  );
}

/** Parses a user-typed amount, accepting both "1 234,50" and "1234.50". Returns null if invalid. */
export function parseAmount(input: string): number | null {
  const cleaned = input.replace(/[\s ]/g, "").replace(",", ".");
  if (cleaned === "") return 0;
  if (!/^-?\d+(\.\d{0,2})?$/.test(cleaned)) return null;
  return Number(cleaned);
}
