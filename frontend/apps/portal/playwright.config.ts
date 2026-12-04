import { defineConfig, devices } from "@playwright/test";

/**
 * End-to-end smoke test. Needs the API (ERP_API_URL, default :5100) and the portal on :3000:
 *   docker compose up -d && dotnet run --project backend/src/Hosts/ErpMini.Host
 *   pnpm --filter @erp/portal build && pnpm --filter @erp/portal start
 */
export default defineConfig({
  testDir: "./e2e",
  timeout: 60_000,
  use: {
    baseURL: process.env.PORTAL_URL ?? "http://localhost:3000",
    trace: "off",
    // Optional: use an already installed Chromium instead of `playwright install`.
    launchOptions: process.env.PW_CHROMIUM_PATH ? { executablePath: process.env.PW_CHROMIUM_PATH } : undefined,
  },
  projects: [{ name: "chromium", use: { ...devices["Desktop Chrome"] } }],
});
