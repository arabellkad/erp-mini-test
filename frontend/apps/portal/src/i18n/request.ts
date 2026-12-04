import { getRequestConfig } from "next-intl/server";
import { hasLocale } from "next-intl";
import { routing } from "./routing";

type Messages = Record<string, unknown>;

/** Deep-merges message trees so every package can contribute to shared namespaces such as `errors`. */
function merge(...trees: Messages[]): Messages {
  const result: Messages = {};
  for (const tree of trees) {
    for (const [key, value] of Object.entries(tree)) {
      const existing = result[key];
      result[key] =
        existing && typeof existing === "object" && value && typeof value === "object"
          ? merge(existing as Messages, value as Messages)
          : value;
    }
  }
  return result;
}

/** Messages of the platform and of every module enabled in this portal. */
export default getRequestConfig(async ({ requestLocale }) => {
  const requested = await requestLocale;
  const locale = hasLocale(routing.locales, requested) ? requested : routing.defaultLocale;

  const [common, portal, accounting] = await Promise.all([
    import(`@erp/i18n/messages/${locale}.json`),
    import(`../../messages/${locale}.json`),
    import(`@erp/module-accounting/messages/${locale}.json`),
  ]);

  return {
    locale,
    messages: merge(common.default, portal.default, accounting.default),
  };
});
