/**
 * Server start hook. The country check uses Node-only APIs (process.exit), so it lives in its own
 * module and is imported only in the Node.js runtime; the Edge build never sees it.
 */
export async function register() {
  if (process.env.NEXT_RUNTIME === "nodejs") {
    const { checkInstanceCountry } = await import("./instrumentation-node");
    await checkInstanceCountry();
  }
}
