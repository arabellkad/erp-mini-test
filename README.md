# ERP Mini

A modular ERP for Slovak companies. The first module is **double-entry accounting**
(*Modul podvojného účtovníctva*); inventory, payroll, HR, DMS, document production and
templates/data-contract management will follow as independent modules.

| Part | Stack |
| --- | --- |
| Backend | .NET 10 LTS, ASP.NET Core minimal APIs, EF Core 10, PostgreSQL 17 |
| Frontend | Next.js 16 (App Router), React 19, TanStack Query, next-intl, Tailwind CSS 4 |
| Repo | Monorepo: `backend/` (.NET solution), `frontend/` (pnpm + Turborepo workspace) |

## Quick start

Prerequisites: .NET SDK 10, Node 20+, pnpm 10, Docker.

```bash
# 1. Database
docker compose up -d

# 2. API on http://localhost:5100 (applies migrations in Development; API docs at /scalar)
cd backend
dotnet tool restore
dotnet run --project src/Hosts/ErpMini.Host

# 3. Portal on http://localhost:3000
cd frontend
pnpm install
pnpm --filter @erp/portal dev
```

Open http://localhost:3000, create an account and a company, then a fiscal year.
The Slovak chart of accounts (účtová osnova) is created for you.

Each instance runs for one country, which cannot change once the database exists (ADR 0005). Development
uses Slovakia. Elsewhere, set `Erp__Country=SK` for the API and `NEXT_PUBLIC_ERP_COUNTRY=SK` when
building the portal.

## What the accounting module does

- **Fiscal years** (účtové obdobia): 1–15 months, monthly periods that can be locked.
- **Chart of accounts** (účtový rozvrh) per fiscal year. It is seeded from the standard Slovak
  osnova (synthetic accounts in sk/en), and you add analytic accounts (e.g. `221001`). Postings
  go only to leaf accounts.
- **Journal** (účtovný denník):
  - Entries start as drafts; posting checks MD = D and assigns the document number from the
    number series (`ID2600001`).
  - Posted entries are immutable. A correction is a **storno**: the same lines with negative
    amounts (červené storno).
- **Posting templates** (predkontácie): named posting patterns such as "nákup materiálu:
  112 základ + 343 DPH / 321 celkom", grouped by agenda (general, received invoices, issued
  invoices, bank, cash). In a journal entry you pick one, enter the amount with or without VAT,
  and the lines are filled in with the VAT split. A company gets a standard set of 27 with its
  first fiscal year, and can edit them or add its own.
- **Reports**: trial balance (obratová predvaha), general ledger (hlavná kniha), account
  statement (karta účtu) and journal, each with CSV export.
- **Year closing**:
  - Result accounts close to 710, the profit or loss moves to 702, and balance-sheet accounts
    close to 702.
  - The next year is opened via 701, with the result on 431.
  - A closed year can be reopened, which removes the generated entries.
- **Tenancy**: every record belongs to a company. A login can belong to several companies, and
  the active one is chosen in the portal.

## Tests

```bash
cd backend && dotnet test     # domain + integration (Testcontainers, needs Docker) + architecture
cd frontend && pnpm lint && pnpm typecheck && pnpm build
# End-to-end (API and portal running; set PW_CHROMIUM_PATH to use an installed Chromium):
pnpm --filter @erp/portal e2e
```

## Documentation

- [Architecture](docs/architecture.md): module boundaries, tenancy, auth and i18n.
- [Adding a module](docs/adding-a-module.md)
- [Decision records](docs/adr/)
