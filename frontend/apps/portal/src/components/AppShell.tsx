"use client";

import { useEffect, useState } from "react";
import { useLocale, useTranslations } from "next-intl";
import { localeNames } from "@erp/i18n";
import { Button, Select, Spinner, cn } from "@erp/ui";
import { Link, usePathname, useRouter } from "@/i18n/navigation";
import { routing } from "@/i18n/routing";
import { modules } from "@/modules";
import { SessionProvider, useSessionActions, useSessionQuery } from "./session";

export function AppShell({ children }: { children: React.ReactNode }) {
  const t = useTranslations();
  const locale = useLocale();
  const router = useRouter();
  const pathname = usePathname();
  const { data: session, error, isLoading } = useSessionQuery();
  const actions = useSessionActions();
  // The mobile menu is open for the page it was opened on, so navigating closes it.
  const [menuOpenAt, setMenuOpenAt] = useState<string | null>(null);
  const menuOpen = menuOpenAt === pathname;

  useEffect(() => {
    if (error) router.replace(`/login?next=${encodeURIComponent(`/${locale}${pathname}`)}`);
  }, [error, router, locale, pathname]);

  if (isLoading || !session) {
    return <div className="p-6"><Spinner label={t("common.loading")} /></div>;
  }

  const hasCompany = !!session.activeCompanyId;

  const nav = (
    <nav className="flex flex-col gap-6" aria-label={t("shell.navigation")}>
      <Link href="/" className={navClass(pathname === "/")}>{t("shell.home")}</Link>
      {hasCompany
        ? modules.map((m) => (
            <div key={m.key}>
              <p className="mb-2 px-3 text-xs font-semibold uppercase tracking-wide text-fg-muted">{t(`${m.key}.nav.module`)}</p>
              <ul className="flex flex-col gap-0.5">
                {m.items.map((item) => (
                  <li key={item.path}>
                    <Link href={item.path} className={navClass(pathname.startsWith(item.path))}>{t(`${m.key}.nav.${item.key}`)}</Link>
                  </li>
                ))}
              </ul>
            </div>
          ))
        : null}
    </nav>
  );

  return (
    <SessionProvider value={session}>
      <div className="min-h-dvh lg:grid lg:grid-cols-[16rem_1fr]">
        <aside className="hidden border-r border-line bg-surface px-3 py-5 lg:block">
          <p className="mb-6 px-3 text-lg font-semibold">{t("common.appName")}</p>
          {nav}
        </aside>

        <div className="flex min-w-0 flex-col">
          <header className="sticky top-0 z-10 flex flex-wrap items-center gap-3 border-b border-line bg-surface/95 px-4 py-3 backdrop-blur sm:px-6">
            <Button variant="ghost" size="sm" className="lg:hidden" aria-expanded={menuOpen} onClick={() => setMenuOpenAt(menuOpen ? null : pathname)}>
              ☰ <span className="sr-only">{t("shell.menu")}</span>
            </Button>
            <span className="font-semibold lg:hidden">{t("common.appName")}</span>

            {session.companies.length > 0 ? (
              <Select
                className="w-auto max-w-[16rem]"
                aria-label={t("shell.company")}
                value={session.activeCompanyId ?? ""}
                onChange={async (e) => {
                  if (e.target.value === "__new") {
                    router.push("/companies/new");
                    return;
                  }
                  await actions.selectCompany(e.target.value);
                  router.push("/");
                }}
              >
                {session.companies.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
                <option value="__new">+ {t("shell.newCompany")}</option>
              </Select>
            ) : null}

            <div className="ml-auto flex items-center gap-2">
              <Select
                className="w-auto"
                aria-label={t("common.language")}
                value={locale}
                onChange={(e) => router.replace(pathname, { locale: e.target.value })}
              >
                {routing.locales.map((l) => <option key={l} value={l}>{localeNames[l]}</option>)}
              </Select>
              <span className="hidden text-sm text-fg-muted sm:inline">{session.user.displayName}</span>
              <Button
                variant="secondary"
                size="sm"
                onClick={async () => {
                  await actions.signOut();
                  router.replace("/login");
                }}
              >
                {t("shell.signOut")}
              </Button>
            </div>
          </header>

          {menuOpen ? <div className="border-b border-line bg-surface px-3 py-4 lg:hidden">{nav}</div> : null}

          <main className="mx-auto w-full max-w-7xl flex-1 px-4 py-6 sm:px-6">{children}</main>
        </div>
      </div>
    </SessionProvider>
  );
}

function navClass(active: boolean) {
  return cn(
    "block rounded-md px-3 py-2 text-sm",
    active ? "bg-accent/10 font-medium text-accent" : "text-fg hover:bg-muted",
  );
}
