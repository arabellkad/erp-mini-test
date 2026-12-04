import type { NextConfig } from "next";
import createNextIntlPlugin from "next-intl/plugin";

const withNextIntl = createNextIntlPlugin("./src/i18n/request.ts");

const config: NextConfig = {
  // Workspace packages ship TypeScript source.
  transpilePackages: ["@erp/ui", "@erp/i18n", "@erp/api-client", "@erp/auth", "@erp/module-accounting"],
  poweredByHeader: false,
};

export default withNextIntl(config);
