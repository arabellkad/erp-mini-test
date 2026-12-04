import { NextResponse, type NextRequest } from "next/server";

/**
 * Backend-for-frontend session handling. Tokens live in httpOnly cookies and never reach
 * browser JavaScript; the browser calls the portal (`/api/erp/...`), and the portal calls
 * the ERP API with the bearer token and the active company.
 */
import { cookieNames } from "./cookies";

export { cookieNames };

const REFRESH_MARGIN_MS = 30_000;

export function apiUrl(): string {
  return (process.env.ERP_API_URL ?? "http://localhost:5100").replace(/\/$/, "");
}

interface AuthResponse {
  accessToken: string;
  accessTokenExpiresAt: string;
  refreshToken: string;
  refreshTokenExpiresAt: string;
  user: { id: string; email: string; displayName: string; preferredLanguage: string };
}

const secure = process.env.NODE_ENV === "production";

function setSession(response: NextResponse, auth: AuthResponse) {
  const base = { httpOnly: true, secure, sameSite: "lax" as const, path: "/" };
  const refreshExpires = new Date(auth.refreshTokenExpiresAt);
  response.cookies.set(cookieNames.accessToken, auth.accessToken, { ...base, expires: refreshExpires });
  response.cookies.set(cookieNames.accessTokenExpires, auth.accessTokenExpiresAt, { ...base, expires: refreshExpires });
  response.cookies.set(cookieNames.refreshToken, auth.refreshToken, { ...base, expires: refreshExpires });
}

export function clearSession(response: NextResponse) {
  for (const name of Object.values(cookieNames)) {
    response.cookies.delete(name);
  }
}

async function callApi(path: string, init: RequestInit & { locale?: string | null } = {}) {
  const headers = new Headers(init.headers);
  if (init.locale) headers.set("Accept-Language", init.locale);
  return fetch(`${apiUrl()}${path}`, { ...init, headers, cache: "no-store" });
}

async function relay(apiResponse: Response): Promise<NextResponse> {
  const body = await apiResponse.arrayBuffer();
  const headers = new Headers();
  for (const name of ["content-type", "content-disposition", "location"]) {
    const value = apiResponse.headers.get(name);
    if (value) headers.set(name, value);
  }
  return new NextResponse(apiResponse.status === 204 ? null : body, { status: apiResponse.status, headers });
}

/** POST /api/auth/login and /api/auth/register: sign in and set the session cookies. */
export async function signIn(request: NextRequest, kind: "login" | "register"): Promise<NextResponse> {
  const apiResponse = await callApi(`/api/auth/${kind}`, {
    method: "POST",
    headers: { "content-type": "application/json" },
    body: await request.text(),
    locale: request.headers.get("accept-language"),
  });
  if (!apiResponse.ok) return relay(apiResponse);

  const auth = (await apiResponse.json()) as AuthResponse;
  const response = NextResponse.json({ user: auth.user });
  setSession(response, auth);
  return response;
}

export async function signOut(request: NextRequest): Promise<NextResponse> {
  const refreshToken = request.cookies.get(cookieNames.refreshToken)?.value;
  if (refreshToken) {
    await callApi("/api/auth/logout", {
      method: "POST",
      headers: { "content-type": "application/json" },
      body: JSON.stringify({ refreshToken }),
    }).catch(() => undefined);
  }
  const response = new NextResponse(null, { status: 204 });
  clearSession(response);
  return response;
}

/** A valid access token, refreshing it first if it is about to expire. */
async function accessToken(request: NextRequest, force = false): Promise<{ token?: string; refreshed?: AuthResponse }> {
  const token = request.cookies.get(cookieNames.accessToken)?.value;
  const expires = Date.parse(request.cookies.get(cookieNames.accessTokenExpires)?.value ?? "");
  if (token && !force && Number.isFinite(expires) && expires - Date.now() > REFRESH_MARGIN_MS) {
    return { token };
  }

  const refreshToken = request.cookies.get(cookieNames.refreshToken)?.value;
  if (!refreshToken) return {};
  const apiResponse = await callApi("/api/auth/refresh", {
    method: "POST",
    headers: { "content-type": "application/json" },
    body: JSON.stringify({ refreshToken }),
  });
  if (!apiResponse.ok) return {};
  const refreshed = (await apiResponse.json()) as AuthResponse;
  return { token: refreshed.accessToken, refreshed };
}

function unauthorized(): NextResponse {
  const response = NextResponse.json(
    { status: 401, code: "auth.not_authenticated", title: "Authentication is required." },
    { status: 401 },
  );
  clearSession(response);
  return response;
}

/**
 * GET /api/session: the user, their companies and the active company.
 * `?refresh=1` forces a new access token (needed after creating a company).
 */
export async function session(request: NextRequest): Promise<NextResponse> {
  const force = request.nextUrl.searchParams.get("refresh") === "1";
  const { token, refreshed } = await accessToken(request, force);
  if (!token) return unauthorized();

  const apiResponse = await callApi("/api/auth/me", {
    headers: { authorization: `Bearer ${token}` },
    locale: request.headers.get("accept-language"),
  });
  if (apiResponse.status === 401) return unauthorized();
  if (!apiResponse.ok) return relay(apiResponse);

  const me = (await apiResponse.json()) as { user: unknown; companies: { id: string }[] };
  const selected = request.cookies.get(cookieNames.company)?.value;
  const activeCompanyId = me.companies.some((c) => c.id === selected) ? selected : me.companies[0]?.id ?? null;

  const response = NextResponse.json({ ...me, activeCompanyId });
  if (refreshed) setSession(response, refreshed);
  if (activeCompanyId && activeCompanyId !== selected) {
    response.cookies.set(cookieNames.company, activeCompanyId, { httpOnly: true, secure, sameSite: "lax", path: "/" });
  }
  return response;
}

/** POST /api/session/company { companyId }: switch the active company. */
export async function selectCompany(request: NextRequest): Promise<NextResponse> {
  const { companyId } = (await request.json()) as { companyId?: string };
  if (!companyId) return NextResponse.json({ code: "tenant.not_selected" }, { status: 400 });
  const response = new NextResponse(null, { status: 204 });
  response.cookies.set(cookieNames.company, companyId, { httpOnly: true, secure, sameSite: "lax", path: "/" });
  return response;
}

/** /api/erp/[...path]: forwards the call to the ERP API with the token and company. */
export async function proxy(request: NextRequest, path: string[]): Promise<NextResponse> {
  // Only API resources are forwarded. Token endpoints stay server-side so tokens never reach the browser.
  if (path[0] !== "api" || path[1] === "auth") {
    return NextResponse.json({ status: 404, code: "http.404", title: "Not found." }, { status: 404 });
  }

  const { token, refreshed } = await accessToken(request);
  if (!token) return unauthorized();

  const headers = new Headers({ authorization: `Bearer ${token}` });
  for (const name of ["content-type", "accept", "accept-language"]) {
    const value = request.headers.get(name);
    if (value) headers.set(name, value);
  }
  const company = request.cookies.get(cookieNames.company)?.value;
  if (company) headers.set("X-Company-Id", company);

  const target = `${apiUrl()}/${path.map(encodeURIComponent).join("/")}${request.nextUrl.search}`;
  const hasBody = !["GET", "HEAD"].includes(request.method);
  const apiResponse = await fetch(target, {
    method: request.method,
    headers,
    body: hasBody ? await request.arrayBuffer() : undefined,
    cache: "no-store",
  });

  const response = await relay(apiResponse);
  if (refreshed) setSession(response, refreshed);
  return response;
}
