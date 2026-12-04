# 2. Tenancy by company with memberships in the token

**Status:** accepted (2026-12-04)

## Context
- Customers have several companies (účtovné jednotky).
- A login may work for several companies, and later with different roles in each.
- Modules may run in separate hosts.

## Decision
- Every business row has `CompanyId`, enforced by EF global query filters and a save-time check.
- JWT access tokens carry the user's company memberships. The active company is chosen per
  request with `X-Company-Id`.
- Authorization is permission-based, and in v1 all members hold all permissions.
- The browser never sees tokens; the Next.js portal acts as a BFF with httpOnly cookies.

## Consequences
- Adding roles later changes only the permission handler and the identity schema. It needs no
  data migration in the modules.
- A removed membership stays valid until the access token expires (≤ 15 minutes).
