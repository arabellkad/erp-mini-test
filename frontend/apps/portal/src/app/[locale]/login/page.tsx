"use client";

import { Suspense, useState } from "react";
import { useSearchParams } from "next/navigation";
import { useLocale, useTranslations } from "next-intl";
import { useErrorMessage } from "@erp/module-accounting";
import { Alert, Button, Card, CardBody, Field, Input } from "@erp/ui";
import { useSessionActions } from "@/components/session";

function LoginForm() {
  const t = useTranslations("login");
  const locale = useLocale();
  const params = useSearchParams();
  const errorMessage = useErrorMessage();
  const actions = useSessionActions();
  const [mode, setMode] = useState<"login" | "register">("login");
  const [form, setForm] = useState({ email: "", password: "", displayName: "" });
  const [error, setError] = useState<unknown>(null);
  const [busy, setBusy] = useState(false);

  async function submit(e: React.FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try {
      const body = mode === "login"
        ? { email: form.email, password: form.password }
        : { ...form, preferredLanguage: locale };
      await actions.signIn(mode, body, locale);
      const next = params.get("next");
      // Full navigation so the proxy sees the new session cookie.
      window.location.assign(next && next.startsWith("/") && !next.startsWith("//") ? next : `/${locale}`);
    } catch (err) {
      setError(err);
      setBusy(false);
    }
  }

  return (
    <Card className="w-full max-w-sm">
      <CardBody>
        <h1 className="mb-1 text-xl font-semibold">{mode === "login" ? t("title") : t("registerTitle")}</h1>
        <p className="mb-6 text-sm text-fg-muted">{t("subtitle")}</p>
        <form className="flex flex-col gap-4" onSubmit={submit}>
          {mode === "register" ? (
            <Field label={t("displayName")} htmlFor="displayName">
              <Input id="displayName" required autoComplete="name" value={form.displayName}
                onChange={(e) => setForm({ ...form, displayName: e.target.value })} />
            </Field>
          ) : null}
          <Field label={t("email")} htmlFor="email">
            <Input id="email" type="email" required autoComplete="email" value={form.email}
              onChange={(e) => setForm({ ...form, email: e.target.value })} />
          </Field>
          <Field label={t("password")} htmlFor="password" hint={mode === "register" ? t("passwordHint") : undefined}>
            <Input id="password" type="password" required minLength={mode === "register" ? 8 : undefined}
              autoComplete={mode === "login" ? "current-password" : "new-password"} value={form.password}
              onChange={(e) => setForm({ ...form, password: e.target.value })} />
          </Field>
          {error ? <Alert>{errorMessage(error)}</Alert> : null}
          <Button type="submit" disabled={busy}>{mode === "login" ? t("submit") : t("register")}</Button>
        </form>
        <button type="button" className="mt-4 text-sm text-accent hover:underline"
          onClick={() => { setMode(mode === "login" ? "register" : "login"); setError(null); }}>
          {mode === "login" ? t("noAccount") : t("haveAccount")}
        </button>
      </CardBody>
    </Card>
  );
}

export default function LoginPage() {
  return (
    <main className="flex min-h-dvh items-center justify-center px-4 py-10">
      <Suspense>
        <LoginForm />
      </Suspense>
    </main>
  );
}
