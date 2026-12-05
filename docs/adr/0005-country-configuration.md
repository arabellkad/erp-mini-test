# 5. Country configuration (country packs)

**Status:** accepted (2026-12-05). Phases 1 and 2 are implemented; see "Phases 1 and 2 as built".

## Context

ERP Mini starts with Slovak accounting. Czech, Polish and Hungarian versions are planned. Accounting
is national: each country has its own law, chart of accounts, closing procedure, VAT rates, tax
reports, company identifiers and bank formats. Payroll and HR, which come later, are even more
country-specific.

Requirements:

- **One country per instance.** The country is chosen when an instance is installed and cannot
  change afterwards.
- **UI languages are the country's language plus English.** A user of a Slovak instance cannot
  switch to Czech. A user of a Polish instance cannot pick the Slovak chart of accounts.
- **Rules the law fixes are not user choices.** The chart of accounts, the closing scheme and the
  VAT rates come from the country, not from settings a user could change.
- **Czech first.** Czech and Slovak accounting share their origin (the Czechoslovak chart of
  accounts and law of 1991), so Czech is the cheapest second country and the best test of the
  design.

Today the Slovak rules are spread through the code:

| Where | What is Slovak |
| --- | --- |
| `Infrastructure/Seed/chart-of-accounts.json` | The chart of accounts |
| `Domain/Closing/YearClosing.cs` | Closing accounts 701 / 702 / 710 / 431 |
| `Domain/Journal/NumberSeries.cs` | Document types ID, BV, PD, OF, DF and their sk names |
| `Domain/Templates/StandardPostingTemplates.cs` | The standard predkontácie, 23 % VAT |
| `Domain/FiscalYears/FiscalYear.cs` | The 15-month maximum length |
| `Platform.Identity`: `CompanyEndpoints`, `Entities` | IČO rule, IČ DPH field, base currency EUR, preferred language sk |
| `Infrastructure/PlatformCoreExtensions.cs` | Supported cultures sk, en, cs, pl, hu; default sk |
| `Accounting.Api/AccountingEndpoints.cs` | CSV column headers in Slovak |
| `frontend/packages/i18n` | `locales`, `defaultLocale = "sk"` |

The domain is otherwise portable. Year closing decides what to close by each account's stored
type (asset, liability, expense, revenue), not by its first digit. Countries that use other
account classes (Hungary uses classes 1–9) therefore only need a chart that sets the types correctly.

## Decision

### 1. The country is an instance setting, fixed at installation

- **Configuration.** `Erp:Country` holds an ISO 3166 code: `SK`, `CZ`, later `PL` and `HU`. In
  Docker or Kubernetes it is the environment variable `Erp__Country`. In production it has no
  default; Development defaults to `SK`.
- **Recorded on first start.** The platform migration creates a single-row table
  `platform.instance (country, created_at)`. The first start writes the configured country.
- **Checked on every start.** Each later start compares the configuration with the stored country
  and stops with a clear error if they differ.
  - So the country cannot be changed by editing configuration. A different country means a new
    instance, with data moved by export and import.
  - Existing databases have no row yet. They are recorded as `SK` on the first start of the new
    version, which refuses to start if the configuration says otherwise.
- **Exposed read-only.** `GET /api/instance` (anonymous) returns:
  - the country;
  - the UI languages and the default language;
  - the currency and time zone.

  The portal and future apps use it. Nothing in the API can change it.

### 2. Country packs

A *country pack* holds everything a country defines. It is split along module boundaries, so each
module owns its own national rules, the same way it owns its schema:

| Part | Lives in | Contains |
| --- | --- | --- |
| **Platform profile** | `backend/src/Countries/ErpMini.Countries.<CC>` | Languages, currency, time zone, company identifiers (fields, formats, checksums, labels), address rules, public register lookup |
| **Accounting pack** | `Accounting.Infrastructure/Countries/<cc>/` | Chart of accounts and its rules, closing scheme, fiscal-year limits, default number series, VAT rates, standard predkontácie, report layouts, bank statement formats, exchange-rate source |
| **Later modules** | `<Module>.Infrastructure/Countries/<cc>/` | For example payroll's contribution rates and HR's statutory forms |

- **Data versus code.**
  - Lists ship as embedded JSON, as the chart already does: accounts, document types, templates,
    VAT rates, report rows.
  - Algorithms ship as small classes behind interfaces: identifier checksums, VAT rounding, the
    closing scheme, statement parsers.
- **Selection.** At startup each module selects its pack by the instance country and registers it
  as a singleton:
  - `ICountryProfile` in the platform;
  - `IAccountingCountryPack` in accounting.

  A country without a pack for a module disables that module in that instance.
- **Effective dates.** Rules that change over time are dated:
  - VAT rates carry `validFrom` and `validTo`. Slovakia changed them in 2025, the Czech Republic
    in 2024.
  - Chart templates are versioned by the year they take effect.

  An entry uses the rules valid on its date.

### 3. Languages

- **Allowed languages.** The country language and English, and only these:
  - `sk` + `en`;
  - `cs` + `en`;
  - `pl` + `en`;
  - `hu` + `en`.
- **The default language** is the country's.
- **Backend.** Request localization accepts only the instance's two languages; anything else falls
  back to the default. A user's preferred language is checked against the same list. The CSV
  headers become translated per language.
- **Stored names** (`LocalizedText`) are written in the instance's two languages only.
- **Frontend.** The portal reads `ERP_COUNTRY` at server start and builds the next-intl routing from
  it:
  - `locales = [countryLanguage, "en"]`;
  - `defaultLocale = countryLanguage`.

  It also checks that `/api/instance` reports the same country, and refuses to serve if not. The
  message files for all languages stay in the repository; an instance can only route to its own two.

### 4. Instance-level versus company-level

The country is fixed per instance. Some legally relevant choices still differ between companies of
the same country, so they live on the company or its fiscal year:

| Per instance (country pack) | Per company |
| --- | --- |
| Chart template and which levels are binding | The company's own analytic accounts, and in CZ its own synthetic accounts |
| Closing scheme and closing accounts | Fiscal year: calendar or hospodářský rok |
| VAT rates and their validity | VAT payer or not; monthly or quarterly VAT period |
| Allowed accounting regimes | Regime: double-entry, and in CZ full or reduced scope; size category (mikro, malá, …) |
| Currency | (Open question: functional currency other than CZK in CZ) |
| Identifier formats and checksums | The company's own identifiers |
| Standard number series and predkontácie | The company's edits to them |

---

## Settings catalogue: Slovakia and the Czech Republic

The values below are the starting point for the Czech pack. **A Czech accountant must review them
before release**, especially the rows marked *verify*. Most come from the law, which changes.

### Legal basis

| Setting | SK | CZ |
| --- | --- | --- |
| Accounting act | Zákon č. 431/2002 Z. z. o účtovníctve | Zákon č. 563/1991 Sb., o účetnictví |
| Chart and procedures | Opatrenie MF SR č. 23054/2002-92 (postupy účtovania a rámcová účtová osnova) | Vyhláška č. 500/2002 Sb. and the České účetní standardy pro podnikatele (ČÚS 001–024) |
| VAT act | Zákon č. 222/2004 Z. z. o DPH | Zákon č. 235/2004 Sb., o DPH |

### Platform profile

| Setting | SK | CZ |
| --- | --- | --- |
| UI languages | `sk`, `en` | `cs`, `en` |
| Currency | EUR | CZK |
| Cash rounding of payments | to 0.05 € (since 07/2022) | to whole koruna; the difference is posted as haléřové vyrovnání |
| Time zone | Europe/Bratislava | Europe/Prague |
| Date / number format | `dd.MM.yyyy`, `1 234,56` | `dd.MM.yyyy` (official form `d. M. yyyy`), `1 234,56` |
| Company identifiers | IČO (8 digits), DIČ (10 digits), IČ DPH (`SK` + 10 digits) | IČO (8 digits, mod-11 checksum), DIČ (`CZ` + 8–10 digits); there is no separate VAT number |
| Postal code | `123 45` | `123 45` |
| Company register lookup | RPO / ORSR (*verify API terms*) | ARES (public REST API) |

### Accounting pack

| Setting | SK | CZ |
| --- | --- | --- |
| **Binding level of the chart** | Synthetic accounts (3 digits, number and name) are prescribed. Companies add analytic accounts. Whether own synthetic accounts within a group are allowed is *to be verified* with a Slovak accountant; until then the app allows only the chart's synthetic accounts. | Only **classes and account groups** (2 digits) are binding. Companies choose their own **synthetic accounts** within the groups, usually following the recommended směrná účtová osnova. |
| Effect in the app | `ChartRules` with `SyntheticAccountPolicy.ChartOnly`: new synthetic accounts must be in the chart (`accounting.account.synthetic_not_in_chart`); existing ones keep `accounting.account.synthetic_immutable` | `SyntheticAccountPolicy.WithinChartGroups`: own synthetic accounts only within an existing group (`accounting.account.group_not_in_chart`) |
| Account classes | 0–7 balance-sheet, result and closing; 8–9 internal (vnútroorganizačné účtovníctvo) | 0–7; 8–9 internal (vnitropodnikové účetnictví) |
| Classes allowed in the app | 0–7. Classes 8 and 9 are rejected (`accounting.account.class_not_allowed`): the law permits them for internal accounting, but year closing would treat them as financial accounts. They open with a future internal-accounting feature. | Same |
| Typical names | 311 Odberatelia, 321 Dodávatelia, 211 Pokladnica, 221 Bankové účty | 311 Pohledávky z obchodních vztahů, 321 Dluhy z obchodních vztahů (names since the 2016 amendment), 211 Pokladna, 221 Bankovní účty |
| Chart seed | Current `chart-of-accounts.json` | A new `cz/chart-of-accounts.json` from the official groups and the směrná osnova, with cs and en names. It must not be translated from the Slovak chart: numbers mostly match, but names and individual accounts differ. |
| Closing accounts | 701 Začiatočný účet súvahový, 702 Konečný účet súvahový, 710 Účet ziskov a strát, 431 Výsledok hospodárenia v schvaľovaní | 701 Počáteční účet rozvažný, 702 Konečný účet rozvažný, 710 Účet zisků a ztrát, 431 Výsledek hospodaření ve schvalovacím řízení. The closing scheme is the same; only the names differ. |
| Fiscal year | 12 months, calendar or hospodársky rok; up to 15 months in the cases the law allows (*verify conditions*) | 12 months, calendar or hospodářský rok; longer first period in the cases the law allows (*verify conditions*) |
| Default document types | ID, BV, PD, **OF** (odoslaná faktúra), **DF** (došlá faktúra), UZ, OT | ID, BV, PD, **FV** (faktura vydaná), **FP** (faktura přijatá), UZ (uzávěrka), OT (otevření účtů) |
| VAT rates | 23 % basic, 19 % and 5 % reduced (since 1 Jan 2025) | 21 % basic, 12 % reduced (since 1 Jan 2024); 0 % for some supplies (*verify list*) |
| VAT from an amount including VAT | rate / (100 + rate), rounded to cents | Same formula since the coefficient method ended (*verify*). Document totals may be rounded to whole CZK (*verify how the difference is posted*). |
| Reverse charge | prenesenie daňovej povinnosti | přenesení daňové povinnosti. Both need templates that put VAT on both sides of 343 (see below). |
| VAT reports (later) | Daňové priznanie DPH, kontrolný výkaz, súhrnný výkaz | Přiznání k DPH, kontrolní hlášení, souhrnné hlášení |
| VAT classification | Kontrolný výkaz sections (A.1, B.2, …) | Přiznání rows and kontrolní hlášení sections (A.4, B.2, …) |
| Financial statements (later) | Súvaha, výkaz ziskov a strát (Úč POD), register účtovných závierok | Rozvaha, výkaz zisku a ztráty (vyhláška 500/2002), sbírka listin |
| Retention of records | 10 years | Accounting documents 5 years; financial statements and annual reports 10 years |
| Exchange rates | ECB reference rate | ČNB daily rate (or a fixed rate as the company's policy allows) |
| Bank statement formats | camt.053, MT940 | camt.053, MT940, and the widely used domestic **ABO / GPC** |
| E-invoicing | Mandatory e-invoicing planned from 2027 (Peppol, *verify timeline*) | ISDOC (national XML format, voluntary) |
| Cash registers | eKasa (mandatory online registration of cash sales) | EET was abolished in 2023; a new scheme has been announced (*verify*) |

### Standard predkontácie for CZ

The same set as for Slovakia, adapted:

- **Codes** use FP and FV instead of DF and OF (FP-MAT, FV-SLU, …).
- **Names** are Czech and English.
- **Accounts** come from the Czech chart. For example, 321 Dluhy z obchodních vztahů is the
  counter-account of purchases.
- **VAT** is 21 % for the basic templates. Reduced-rate variants use 12 %.

---

## Design changes

1. **Instance setting and guard.**
   - `Erp:Country`, the `platform.instance` table and the startup check;
   - `GET /api/instance`;
   - `ICountryProfile`, registered from the country code.
2. **Platform profile.** Company identifiers become country-defined:
   - The profile lists the fields (SK: IČO, DIČ, IČ DPH; CZ: IČO, DIČ), their patterns, checksums
     and labels.
   - `CompanyRequest` keeps the current fields for now. Its validator delegates to the profile.
   - `BaseCurrency` defaults to the country currency.
   - Supported cultures and the default culture come from the profile.
3. **Accounting pack interface.** `IAccountingCountryPack` provides:
   - the chart template and its binding level, with the rule for user-created synthetic accounts;
   - the closing scheme, i.e. the accounts that replace the constants in `YearClosingPlan`;
   - fiscal-year limits;
   - default number series;
   - VAT rates by kind and validity;
   - standard predkontácie.

   `EmbeddedChartTemplate`, `NumberSeries.Defaults`, `StandardPostingTemplates` and the
   `YearClosingPlan` constants become its Slovak implementation, with no change in behavior.
4. **VAT rate kinds instead of fixed rates in templates.**
   - A predkontácia stores a *kind*: `basic`, `reduced`, `reduced2`, `zero` or `none`, with an
     optional explicit rate override.
   - The rate is resolved from the pack by the entry's date.
   - When a country changes its rates, as Slovakia did in 2025, no template needs editing, and
     entries dated before the change still get the old rate.
   - This changes the template model introduced in commit `36e018f`, and should be done before
     templates see real use.
5. **Amount kinds for reverse charge.**
   - A template line can take the VAT as "output VAT", so self-assessed VAT appears on both sides
     of 343. CZ and SK reverse charge need this, as do intra-EU acquisitions.
   - The structural balance check extends naturally: the two VAT lines cancel each other.
6. **Frontend.**
   - The portal builds its locales from `ERP_COUNTRY` and checks them against `/api/instance`.
   - The language switcher shows only those two languages.
   - The `cs` message files are added to every package.
   - `@erp/i18n` already has date patterns for cs, pl and hu.

## Poland and Hungary: what they add

These are not designed in detail here, but they confirm that the pack approach is general:

- **Poland.**
  - The law (Ustawa o rachunkowości) prescribes no chart of accounts. Each company writes its own
    *zakładowy plan kont*; the pack ships a commonly used template that companies may change freely.
  - Costs can be kept by type (class 4), by function (class 5), or both, and the closing differs
    accordingly.
  - The tax reports are JPK (SAF-T) files, and KSeF e-invoicing is mandatory.
- **Hungary.**
  - The *számlatükör* uses classes 1–9, with costs by type in class 5 and expenses and revenues in
    classes 8 and 9.
  - The closing scheme is different, so it is the first real use of a second `IClosingScheme`
    implementation.
  - Online invoice reporting to NAV is mandatory.
  - HUF is commonly booked without decimals.

## Consequences

**Positive**
- National rules sit in one place per module and are easy to review with a local accountant.
- Instances cannot drift into a mix of countries. The country guard catches configuration mistakes
  before any data is written.
- Adding a country means adding a pack and message files; the domain code does not change.

**Negative**
- One deployment per country. A group with Slovak and Czech companies needs two instances and two
  logins, until single sign-on across instances exists.
- Packs need maintenance whenever the law changes: VAT rates, charts, report layouts. Effective
  dating makes such changes data updates rather than code changes, but someone must track the law.
- Moving a company between countries is an export and import, not a setting.

## Implementation plan

| Phase | Scope |
| --- | --- |
| 1 | Instance setting, `platform.instance`, startup guard, `/api/instance`. Platform profile and accounting pack interfaces, with today's Slovak behavior moved behind them. The portal builds its locales from the country. |
| 2 | VAT rate kinds with effective dates in predkontácie; amount kinds for reverse charge |
| 3 | Czech pack: chart (reviewed by a Czech accountant), CZ chart rules for synthetic accounts, closing names, FV/FP series, VAT 21/12, standard predkontácie, IČO/DIČ validation, `cs` messages in every package |
| 4 | Built with the features that need them: ABO/GPC and camt.053 import (bank statements), ČNB and ECB rates (foreign currency), ARES and RPO lookup (companies), statements and VAT reports (reporting) |

### Phases 1 and 2 as built

Where the implementation differs from the text above, the implementation is current:

- **Pack locations.** Packs are folders in existing projects, not separate projects:
  - the platform profile is `ErpMini.Infrastructure/Countries` (`ICountryProfile` in the shared kernel);
  - the accounting pack is `Accounting.Infrastructure/Countries/<CC>/` (`IAccountingCountryPack` in
    `Accounting.Application`), with the chart in `Countries/<CC>/chart-of-accounts.json`.

  A separate project per country can come later, when a pack grows large.
- **Missing pack.** An instance whose country has no accounting pack fails at startup with a clear
  message, rather than running without the module. Silently disabling accounting would hide a
  configuration error.
- **Existing databases.** They are recorded with the *configured* country on their first start, not
  with `SK`. Only development data existed when this shipped.
- **Portal country.** The portal reads `NEXT_PUBLIC_ERP_COUNTRY` (default `SK`), not `ERP_COUNTRY` at
  server start. The language switcher and navigation are client components, so the locales must be
  inlined at build time. `instrumentation.ts` compares the value with `/api/instance` at server
  start and exits on a mismatch; an unreachable API only logs a warning.
- **VAT kinds.** They are named `standard`, `reduced`, `secondReduced`, `zero` and `custom`. A
  template without VAT has no kind. Only `custom` stores a rate. The rate is resolved by the
  **document date** (the tax point), and the user can override it for one document. The migration
  `VatRateKinds` maps stored rates 23/19/5/0 to kinds and anything else to `custom`.
- **Reverse charge.** It is a template flag, not a new amount kind. With the flag, the document
  amount is the base and the total equals the base. The template holds VAT lines on both sides of 343,
  and the balance check counts the total as base only. The SK pack's `DF-PDP` is the standard
  example.
- **Stored names.** Names in other languages are not rejected yet. `LocalizedText` falls back to
  English, then to any stored language.
- **Chart rules.** Each accounting pack has `ChartRules`: the account classes a company may use
  and how it may add synthetic accounts. They are checked when an account is created; a synthetic
  account of the official chart takes the chart's type.
- **Not done yet.** The template editor still has fixed SK and EN name fields; it should take them
  from the instance languages before the Czech pack.

## Open questions

1. **CZ synthetic accounts.** Should a Czech company start from the full směrná osnova (proposed),
   or only from the binding groups plus the accounts the standard predkontácie need?
2. **Functional currency.** Recent Czech changes let some companies keep their books in EUR or USD.
   Is this needed for target customers? It would make the currency a per-company setting within
   the country's allowed list. *Verify the rules.*
3. **Rounding of CZK document totals.** Where does the rounding difference go (548/648, or a
   separate analytic account)?
4. **Groups with companies in several countries.** Are two instances acceptable for now, or is
   single sign-on across instances needed early?
5. **Reviewers.** Who confirms the CZ values marked *verify* (a Czech accountant or tax advisor)?
   When does each country pack get a periodic legal review?
