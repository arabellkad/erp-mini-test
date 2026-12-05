/**
 * Languages of the platform. An instance runs in one country (ADR 0005) and offers that country's
 * language plus English; {@link instanceLocales} picks them. A language is usable once every package
 * has its `messages/<code>.json` file: then add it to `localesWithMessages` (and the account names to
 * the country's chart of accounts).
 */
export const allLocales = ["sk", "cs", "pl", "hu", "en"] as const;
export type Locale = (typeof allLocales)[number];

/** Languages whose message files exist in every package. */
export const localesWithMessages: readonly Locale[] = ["sk", "en"];

/** The language of each country an instance can be configured for. */
export const countryLanguages = { SK: "sk", CZ: "cs", PL: "pl", HU: "hu" } as const satisfies Record<string, Locale>;
export type Country = keyof typeof countryLanguages;

export const localeNames: Record<Locale, string> = {
  sk: "Slovenčina",
  en: "English",
  cs: "Čeština",
  pl: "Polski",
  hu: "Magyar",
};

/**
 * The UI languages of an instance of <paramref name="country"/>: the country's language (the default)
 * and English. Throws for an unknown country or a language without messages, so a misconfigured
 * portal fails at build/start instead of showing another country's language.
 */
export function instanceLocales(country: string): { locales: readonly [Locale, "en"]; defaultLocale: Locale } {
  const language = countryLanguages[country.toUpperCase() as Country] as Locale | undefined;
  if (!language) {
    throw new Error(`Unknown ERP country '${country}'. Known: ${Object.keys(countryLanguages).join(", ")}.`);
  }
  if (!localesWithMessages.includes(language)) {
    throw new Error(`The portal has no '${language}' messages yet, so it cannot run for country ${country.toUpperCase()}.`);
  }
  return { locales: [language, "en"], defaultLocale: language };
}

export function isLocale(value: string | undefined): value is Locale {
  return !!value && (allLocales as readonly string[]).includes(value);
}

/** Amount with two decimals and grouping in the locale's style (1 234,50 in Slovak). */
export function formatAmount(value: number, locale: string): string {
  return new Intl.NumberFormat(locale, { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(value);
}

/** Amount for tables: blank instead of 0,00 keeps the debit/credit columns readable. */
export function formatAmountOrBlank(value: number, locale: string): string {
  return value === 0 ? "" : formatAmount(value, locale);
}

type DateOrder = "dmy" | "mdy" | "ymd";

interface DateStyle {
  order: DateOrder;
  separator: string;
  /** Trailing text after the last part (Hungarian dates end with a dot). */
  suffix: string;
  /** Placeholder shown in empty date fields, in the language's own letters. */
  placeholder: string;
}

/**
 * Fixed date patterns per language. Intl's Slovak short format is "4. 12. 2026" (with spaces,
 * no padding), so the patterns are spelled out instead of taken from Intl.
 */
const dateStyles: Record<Locale, DateStyle> = {
  sk: { order: "dmy", separator: ".", suffix: "", placeholder: "dd.mm.rrrr" },
  cs: { order: "dmy", separator: ".", suffix: "", placeholder: "dd.mm.rrrr" },
  pl: { order: "dmy", separator: ".", suffix: "", placeholder: "dd.mm.rrrr" },
  hu: { order: "ymd", separator: ".", suffix: ".", placeholder: "éééé.hh.nn." },
  en: { order: "mdy", separator: "/", suffix: "", placeholder: "mm/dd/yyyy" },
};

function dateStyle(locale: string): DateStyle {
  return dateStyles[locale.slice(0, 2) as keyof typeof dateStyles] ?? dateStyles.en;
}

/** Placeholder for date fields, e.g. "dd.mm.rrrr" in Slovak. */
export function datePlaceholder(locale: string): string {
  return dateStyle(locale).placeholder;
}

/** An ISO date (yyyy-mm-dd) in the locale's pattern: 04.12.2026 in Slovak, 12/04/2026 in English. */
export function formatDate(isoDate: string, locale: string): string {
  const [y, m, d] = isoDate.slice(0, 10).split("-");
  if (!y || !m || !d) return isoDate;
  const { order, separator, suffix } = dateStyle(locale);
  const parts = { d: d.padStart(2, "0"), m: m.padStart(2, "0"), y };
  return order.split("").map((p) => parts[p as keyof typeof parts]).join(separator) + suffix;
}

/** Month and year of an ISO date in words: "január 2026" in Slovak, "January 2026" in English. */
export function formatMonth(isoDate: string, locale: string): string {
  const [y, m] = isoDate.split("-").map(Number);
  return new Intl.DateTimeFormat(locale, { month: "long", year: "numeric", timeZone: "UTC" }).format(
    new Date(Date.UTC(y!, m! - 1, 1)),
  );
}

/**
 * Parses a user-typed date in the locale's order ("4.12.2026", "04. 12. 26") or ISO
 * ("2026-12-04"). Any of . / - and spaces separate the parts; a two-digit year means 20yy.
 * Returns the ISO date, "" for empty input, or null if the text is not a valid date.
 */
export function parseDate(input: string, locale: string): string | null {
  const text = input.trim();
  if (text === "") return "";
  const iso = /^(\d{4})-(\d{1,2})-(\d{1,2})$/.exec(text);
  const parts = iso ? [iso[1]!, iso[2]!, iso[3]!] : text.split(/[\s./-]+/).filter(Boolean);
  if (parts.length !== 3 || parts.some((p) => !/^\d+$/.test(p))) return null;
  const order: DateOrder = iso ? "ymd" : dateStyle(locale).order;
  const value = (key: string) => parts[order.indexOf(key)]!;
  const yearText = value("y");
  if (yearText.length !== 2 && yearText.length !== 4) return null;
  const year = yearText.length === 2 ? 2000 + Number(yearText) : Number(yearText);
  const month = Number(value("m"));
  const day = Number(value("d"));
  const date = new Date(Date.UTC(year, month - 1, day));
  if (date.getUTCFullYear() !== year || date.getUTCMonth() !== month - 1 || date.getUTCDate() !== day) return null;
  return `${String(year).padStart(4, "0")}-${String(month).padStart(2, "0")}-${String(day).padStart(2, "0")}`;
}

/** Parses a user-typed amount, accepting both "1 234,50" and "1234.50". Returns null if invalid. */
export function parseAmount(input: string): number | null {
  const cleaned = input.replace(/[\s ]/g, "").replace(",", ".");
  if (cleaned === "") return 0;
  if (!/^-?\d+(\.\d{0,2})?$/.test(cleaned)) return null;
  return Number(cleaned);
}
