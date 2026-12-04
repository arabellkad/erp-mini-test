import createIntlMiddleware from "next-intl/middleware";
import { NextResponse, type NextRequest } from "next/server";
import { cookieNames } from "@erp/auth/cookies";
import { routing } from "./i18n/routing";

const intl = createIntlMiddleware(routing);
const publicPages = ["/login"];

/**
 * Locale routing plus an optimistic auth check: without a refresh-token cookie the user is sent
 * to the login page. The real check happens in the API on every call.
 */
export default function proxy(request: NextRequest) {
  const [, maybeLocale, ...rest] = request.nextUrl.pathname.split("/");
  const locale = routing.locales.find((l) => l === maybeLocale);
  const path = `/${rest.join("/")}`;

  if (locale && !publicPages.includes(path) && !request.cookies.has(cookieNames.refreshToken)) {
    const url = new URL(`/${locale}/login`, request.url);
    if (path !== "/") url.searchParams.set("next", request.nextUrl.pathname);
    return NextResponse.redirect(url);
  }

  return intl(request);
}

export const config = {
  // Everything except API routes, Next internals and files with an extension.
  matcher: ["/((?!api|_next|_vercel|.*\\..*).*)"],
};
