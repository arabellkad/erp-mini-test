"use client";

import { createContext, useContext } from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { ApiError, type Company } from "@erp/api-client";

export interface Session {
  user: { id: string; email: string; displayName: string; preferredLanguage: string };
  companies: Company[];
  activeCompanyId: string | null;
}

async function fetchJson<T>(url: string, init?: RequestInit): Promise<T> {
  const response = await fetch(url, init);
  if (!response.ok) {
    const body = await response.json().catch(() => ({}));
    throw new ApiError(response.status, body.code ?? `http.${response.status}`, body.title ?? response.statusText, body.details, body.errors);
  }
  return response.status === 204 ? (undefined as T) : response.json();
}

export const sessionKey = ["session"] as const;

export function useSessionQuery() {
  return useQuery({ queryKey: sessionKey, queryFn: () => fetchJson<Session>("/api/session"), retry: false, staleTime: 60_000 });
}

/** Actions that change the session; each one resets cached data that belongs to the old state. */
export function useSessionActions() {
  const qc = useQueryClient();
  return {
    async selectCompany(companyId: string) {
      await fetchJson("/api/session/company", {
        method: "POST",
        headers: { "content-type": "application/json" },
        body: JSON.stringify({ companyId }),
      });
      qc.clear();
    },
    /** Gets a fresh access token, e.g. after creating a company (new membership claim). */
    async refresh() {
      const session = await fetchJson<Session>("/api/session?refresh=1");
      qc.setQueryData(sessionKey, session);
      return session;
    },
    async signOut() {
      await fetchJson("/api/auth/logout", { method: "POST" });
      qc.clear();
    },
    async signIn(kind: "login" | "register", body: Record<string, string>, locale: string) {
      await fetchJson(`/api/auth/${kind}`, {
        method: "POST",
        headers: { "content-type": "application/json", "accept-language": locale },
        body: JSON.stringify(body),
      });
      qc.clear();
    },
  };
}

const SessionContext = createContext<Session | null>(null);

export const SessionProvider = SessionContext.Provider;

export function useSession(): Session {
  const session = useContext(SessionContext);
  if (!session) throw new Error("useSession must be used inside the app shell.");
  return session;
}

export { fetchJson };
