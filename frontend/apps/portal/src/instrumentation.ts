/**
 * Checks at server start that the portal was built for the API's country (ADR 0005): the locales are
 * fixed at build time from NEXT_PUBLIC_ERP_COUNTRY, the API's country comes from `GET /api/instance`.
 * A mismatch stops the server; an unreachable API only warns (it may start later).
 */
export async function register() {
  if (process.env.NEXT_RUNTIME !== "nodejs") return;

  const { instanceCountry } = await import("./i18n/routing");
  const api = process.env.ERP_API_URL ?? "http://localhost:5100";
  let apiCountry: string;
  try {
    const response = await fetch(`${api}/api/instance`, { signal: AbortSignal.timeout(5000) });
    if (!response.ok) throw new Error(`HTTP ${response.status}`);
    apiCountry = ((await response.json()) as { country: string }).country;
  } catch (error) {
    console.warn(`[erp] Could not check the instance country at ${api}/api/instance: ${String(error)}`);
    return;
  }

  if (apiCountry.toUpperCase() !== instanceCountry) {
    console.error(
      `[erp] The portal is built for country ${instanceCountry} (NEXT_PUBLIC_ERP_COUNTRY) but the API runs for ${apiCountry}. ` +
        "Set NEXT_PUBLIC_ERP_COUNTRY to the API's country and rebuild.",
    );
    process.exit(1);
  }
}
