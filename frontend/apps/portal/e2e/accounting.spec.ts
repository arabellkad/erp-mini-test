import { expect, test } from "@playwright/test";

test("register → company → fiscal year → post entry → trial balance", async ({ page }) => {
  const email = `e2e-${Date.now()}@example.com`;

  await page.goto("/sk");
  await expect(page).toHaveURL(/\/sk\/login/);
  await page.getByRole("button", { name: "Nemáte účet? Zaregistrujte sa" }).click();
  await page.getByLabel("Meno").fill("E2E Tester");
  await page.getByLabel("E-mail").fill(email);
  await page.getByLabel("Heslo").fill("E2eTest123");
  await page.getByRole("button", { name: "Zaregistrovať sa" }).click();

  await expect(page.getByText("Zatiaľ nemáte žiadnu firmu.")).toBeVisible();
  await page.getByRole("link", { name: "Nová firma" }).click();
  await page.getByLabel("Obchodné meno").fill("E2E s.r.o.");
  await page.getByLabel("IČO").fill("12345678");
  await page.getByRole("button", { name: "Vytvoriť" }).click();

  await expect(page).toHaveURL(/accounting\/fiscal-years/);
  await page.getByLabel("Začiatok").fill("1.1.2026");
  await page.getByLabel("Koniec").fill("31.12.2026");
  await page.getByRole("button", { name: "Vytvoriť" }).click();
  await expect(page.getByRole("heading", { name: "2026" })).toBeVisible();

  await page.goto("/sk/accounting/journal/new");
  await page.getByLabel("Dátum dokladu").fill("10.3.2026");
  await page.getByLabel("Dátum účtovania").fill("10.3.26");
  await page.getByLabel("Popis").focus();
  await expect(page.getByLabel("Dátum účtovania")).toHaveValue("10.03.2026");
  await page.getByLabel("Popis").fill("Faktúra za služby");
  await page.getByLabel("Účet 1").fill("311");
  await page.getByLabel("MD 1", { exact: true }).fill("1 200,00");
  await page.getByLabel("Účet 2").fill("602");
  await page.getByLabel("D 2", { exact: true }).fill("1000");
  await expect(page.getByRole("cell", { name: "Rozdiel 200,00" })).toBeVisible();
  await page.getByRole("button", { name: "+ Pridať riadok" }).click();
  await page.getByLabel("Účet 3").fill("343");
  await page.getByLabel("D 3", { exact: true }).fill("200");
  await expect(page.getByText("MD = D")).toBeVisible();
  await page.getByRole("button", { name: "Zaúčtovať" }).click();

  await expect(page.getByRole("heading", { name: /ID2600001/ })).toBeVisible();
  await expect(page.getByText("10.03.2026").first()).toBeVisible();

  await page.goto("/sk/accounting/reports");
  const row = page.getByRole("row", { name: /311 Odberatelia/ });
  await expect(row).toContainText("1 200,00");
  await expect(page.getByRole("row", { name: /Spolu/ })).toContainText("1 200,00");
  await page.screenshot({ path: "test-results/trial-balance.png", fullPage: true });

  // Switch language
  await page.getByLabel("Jazyk").selectOption("en");
  await expect(page.getByRole("heading", { name: "Reports" })).toBeVisible();
  await expect(page.getByRole("row", { name: /311 Trade receivables/ })).toContainText("1,200.00");
});

test("predkontácia fills a received invoice with the VAT split", async ({ page }) => {
  await page.goto("/sk/login");
  await page.getByRole("button", { name: "Nemáte účet? Zaregistrujte sa" }).click();
  await page.getByLabel("Meno").fill("E2E Templates");
  await page.getByLabel("E-mail").fill(`e2e-tpl-${Date.now()}@example.com`);
  await page.getByLabel("Heslo").fill("E2eTest123");
  await page.getByRole("button", { name: "Zaregistrovať sa" }).click();
  await page.getByRole("link", { name: "Nová firma" }).click();
  await page.getByLabel("Obchodné meno").fill("Predkontácie s.r.o.");
  await page.getByLabel("IČO").fill("87654321");
  await page.getByRole("button", { name: "Vytvoriť" }).click();
  await page.getByLabel("Začiatok").fill("1.1.2026");
  await page.getByLabel("Koniec").fill("31.12.2026");
  await page.getByRole("button", { name: "Vytvoriť" }).click();
  await expect(page.getByRole("heading", { name: "2026" })).toBeVisible();

  // The first fiscal year brings the standard templates.
  await page.getByRole("link", { name: "Predkontácie" }).click();
  await expect(page.getByRole("heading", { name: "Záväzky – došlé faktúry" })).toBeVisible();
  await expect(page.getByRole("row", { name: /DF-MAT Nákup materiálu na sklad/ })).toBeVisible();

  await page.goto("/sk/accounting/journal/new");
  await page.getByLabel("Predkontácia").selectOption({ label: "DF-MAT – Nákup materiálu na sklad" });
  await page.getByLabel("Suma", { exact: true }).fill("1 230");
  // The rate follows the document date; the field only overrides it.
  await expect(page.getByLabel("Sadzba DPH")).toHaveAttribute("placeholder", /^23\s%$/);
  await page.getByRole("button", { name: "Použiť" }).click();

  await expect(page.getByLabel("Účet 1")).toHaveValue("112");
  await expect(page.getByLabel("MD 1", { exact: true })).toHaveValue("1000,00");
  await expect(page.getByLabel("MD 2", { exact: true })).toHaveValue("230,00");
  await expect(page.getByLabel("D 3", { exact: true })).toHaveValue("1230,00");
  await expect(page.getByLabel("Typ dokladu")).toHaveValue("DF");
  await expect(page.getByLabel("Popis")).toHaveValue("Nákup materiálu na sklad");
  await expect(page.getByText("MD = D")).toBeVisible();
  await page.getByRole("button", { name: "Zaúčtovať" }).click();
  await expect(page.getByRole("heading", { name: /DF2600001/ })).toBeVisible();

  // Reverse charge: the supplier is paid the base, the VAT is on both sides of 343.
  await page.goto("/sk/accounting/journal/new");
  await page.getByLabel("Predkontácia").selectOption({ label: "DF-PDP – Služby z EÚ – prenesenie daňovej povinnosti" });
  await page.getByLabel("Suma", { exact: true }).fill("1000");
  await page.getByRole("button", { name: "Použiť" }).click();
  await expect(page.getByLabel("MD 1", { exact: true })).toHaveValue("1000,00");
  await expect(page.getByLabel("MD 2", { exact: true })).toHaveValue("230,00");
  await expect(page.getByLabel("D 3", { exact: true })).toHaveValue("1000,00");
  await expect(page.getByLabel("D 4", { exact: true })).toHaveValue("230,00");
  await expect(page.getByText("MD = D")).toBeVisible();
});
