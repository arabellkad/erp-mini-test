import nextConfig from "eslint-config-next/core-web-vitals";

const config = [
  ...nextConfig,
  { ignores: [".next/**", "playwright-report/**", "test-results/**"] },
];

export default config;
