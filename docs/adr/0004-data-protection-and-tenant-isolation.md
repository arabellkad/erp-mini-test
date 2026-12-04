# 4. Data protection and tenant isolation

**Status:** proposed (2026-12-04)

## Context

ERP Mini will be operated as a service for many client companies. The data is sensitive:
bookkeeping holds wages, margins, debts and business partners, and later modules add payroll,
HR records and documents. Clients will ask two questions:

1. Can another client see my data?
2. Can *you*, the operator, see my data?

We considered five approaches for the second question:

| # | Approach | Operator can read data? |
| - | --- | --- |
| 1 | Encryption at rest, audit logs, no standing operator access | Technically yes; prevented by process and recorded |
| 2 | Per-tenant keys, optionally held in the customer's own key management service (KMS) | Only while the app processes it; the customer can revoke access at any time |
| 3 | Confidential computing (hardware enclaves with remote attestation) | No, if the hardware vendor is trusted |
| 4 | Dedicated or self-hosted instance per customer | Dedicated: like 1–2. Self-hosted: no |
| 5 | End-to-end encryption (zero-knowledge) | No |

Option 5 was rejected:
- **Logic moves to the browser.** Validation, reports and year closing would run in the client.
- **Lost keys mean lost books.** Lost passwords or keys destroy accounting records that must be
  kept for years. Making recovery safe needs cumbersome escrow schemes.
- **Integrations get harder.** Posting between modules and statutory submissions (tax office,
  social insurance, e-invoicing) need readable data, so they would move into client-run connectors.
- **It costs more to build, run and support.**

Option 3 is deferred (see *Later options*).

## Decision

Three protection levels built on one codebase:

| Level | Who gets it | Contents |
| --- | --- | --- |
| **Standard** | Every tenant | Option 1: encryption in transit and at rest, database-enforced tenant isolation, tamper-evident audit trail, no standing operator access, client-visible access log |
| **Customer-managed keys** | Paid tier | Option 2: sensitive fields encrypted with a per-company key whose master key lives in the customer's KMS. Revoking it makes the data unreadable. |
| **Dedicated / self-hosted** | Larger customers | Option 4: single-tenant deployment, run by us or by the customer |

Per-tenant envelope encryption (the mechanism of the customer-managed-keys level) is also used
**by default with platform-held keys**. This gives every tenant cryptographic deletion
(crypto-shredding), and moving a tenant to customer-managed keys only re-wraps one key.

### Honest limits (to be stated in client-facing material)

- **Standard** and **customer-managed keys** protect against database dumps, stolen backups,
  storage-level access, other tenants and casual operator access. Every access is recorded.
- They do **not** make data invisible to an operator who changes the running application,
  because the application must decrypt data to compute reports.
- Only the **self-hosted** level (and later option 3) offers that.
- Customer-managed keys still add two guarantees: the customer sees every use of their key in
  their own KMS audit log, and can switch access off.

---

## Design

### 1. Standard protection (default for every tenant)

**Encryption in transit**
- TLS 1.2+ on every connection: browser ↔ portal, portal ↔ API, API ↔ PostgreSQL
  (`SSL Mode=VerifyFull`), and between module hosts.
- Internal traffic is never trusted because of its network location; every call carries a token
  (see *Identity and tokens*).

**Encryption at rest**
- Database storage volumes and snapshots encrypted by the hosting provider (or LUKS on own
  hardware).
- Backups (pgBackRest or provider backups) encrypted with a separate backup key held in KMS.
  Backups stay in the EU.

**Tenant isolation in the database (defense in depth)**
- Today isolation relies on EF Core query filters in `ModuleDbContext`. We add PostgreSQL
  **row-level security (RLS)** so that a bug in application code cannot leak another tenant's
  rows:
  ```sql
  ALTER TABLE accounting.journal_entries ENABLE ROW LEVEL SECURITY;
  ALTER TABLE accounting.journal_entries FORCE ROW LEVEL SECURITY;
  CREATE POLICY tenant_isolation ON accounting.journal_entries
    USING (company_id = current_setting('app.company_id')::uuid)
    WITH CHECK (company_id = current_setting('app.company_id')::uuid);
  ```
- A `DbConnectionInterceptor` in `ErpMini.Infrastructure` runs
  `SELECT set_config('app.company_id', @companyId, false)` whenever a connection is opened for a
  request with an active company. Npgsql's pool reset clears it when the connection is returned.
- Every tenant table gets the policy through a migration helper (`migrationBuilder.AddTenantPolicy("journal_entries")`).
- Database roles:

  | Role | Purpose | Rights |
  | --- | --- | --- |
  | `erp_<module>_app` | Runtime, one per module | DML on its own schema only; not the table owner; RLS applies |
  | `erp_<module>_migrator` | Owns the schema, runs migrations | DDL; used only by the deployment pipeline |
  | `erp_platform_jobs` | Cross-tenant platform jobs (e.g. backups check, metrics) | `BYPASSRLS`; every use is audited |

**Tamper-evident business audit trail**
- Posted journal entries already store who created and posted them and when. We add a
  **hash chain per company**:
  `hash = SHA-256(previous_hash ‖ canonical JSON of the posted entry and its lines)`, stored in
  `journal_entries.chain_hash` together with `chain_seq`. The hash is computed when an entry is posted.
- An endpoint `GET /api/accounting/integrity` recomputes the chain and reports the first
  mismatch.
- The current chain head (sequence and hash) is printed on every exported report and on the
  year-closing protocol. A client who keeps those exports can prove that nobody, including the
  operator, rewrote history afterwards.
- Other changes (account edits, period locks, closing and reopening, company settings) go into a
  per-module `audit_events` table, hash-chained per company in the same way:
  `(id, company_id, seq, at, actor_id, actor_kind, action, entity, entity_id, data_hash, chain_hash)`.
  `actor_kind` is `user`, `module` (posting via `IJournalPostingApi`), `support` or `operator`.

**No standing operator access**
- Operators have no database credentials and no access to production secrets by default.
- **Support access is granted by the client.** A company admin grants support access from the
  portal for a limited time (e.g. 24 h) and for a stated reason. This creates a time-limited
  `CompanyMembership` of kind `support` that the permission handler restricts to read-only
  permissions unless the grant says otherwise. It ends automatically.
- **Break-glass access** (incidents only):
  - A second person must approve it.
  - Credentials are just-in-time and expire after at most 4 hours (Vault dynamic database
    credentials or the cloud provider's equivalent).
  - The session is recorded.
  - Each affected tenant gets an entry in their access log and an email notification.

**Client-visible access log**
- All operator and support access events go to a separate, append-only **access log** on
  storage with write-once retention (object lock). Operators cannot change or delete these records.
- A tenant sees its own entries in the portal under *Security → Access log*.

**Identity and tokens**
- JWTs are signed with an **asymmetric key** (ES256) held in KMS instead of today's shared HMAC
  secret. The identity service publishes a JWKS endpoint, so module hosts verify tokens without
  holding any signing secret, and keys rotate without redeploying modules.
- Access tokens stay short-lived (15 min), and refresh tokens rotate (already implemented).
- Passkeys (WebAuthn) and TOTP second factors come later; they are needed before roles and
  external accountants are added.

### 2. Per-tenant envelope encryption (default with platform keys; customer-managed keys as paid tier)

**Key hierarchy**

```
Customer KMS key (customer-managed tier)  ─┐
      or  per-tenant key in our KMS       ─┴─► KEK (key-encryption key, never leaves the KMS)
                                                 │ wraps
                                                 ▼
                                          DEK (data-encryption key, AES-256), per company & version
                                                 │ encrypts
                                                 ▼
                                          sensitive columns in every module
```

- Table `platform.tenant_keys`:
  `(company_id, version, wrapped_dek, kek_provider, kek_ref, status [active|retired|destroyed], created_at)`.
- The application asks the KMS to unwrap a DEK and caches it **in memory only**, per process,
  for at most 10 minutes. DEKs are never written to disk or logs.
- A KMS abstraction in `ErpMini.Infrastructure.Security` hides the provider:
  - `IKeyEncryptionProvider` with implementations for AWS KMS, Azure Key Vault, Google Cloud KMS,
    HashiCorp Vault Transit, and a local file-based provider for development and self-hosting;
  - `ITenantKeyRing` gets the current DEK for a company (`GetCurrentAsync`) or a specific
    version (`GetAsync`).

**Which data is encrypted**

| Encrypted (sensitive) | Plaintext (needed for queries; covered by the standard level) |
| --- | --- |
| Entry descriptions, line texts, external references | Amounts, account numbers, dates, document numbers, statuses |
| Business partner names, addresses, IDs (CRM, invoices) | Ids, foreign keys, company id, fiscal year and period |
| Employee personal data and payroll details (payroll, HR) | Account names from the chart of accounts (not client-specific) |
| Document contents and attachments (DMS) | Technical metadata (sizes, timestamps) |

Amounts stay in plaintext so that reports and year closing keep running as SQL aggregations.
Encrypting them would protect only against database-level exposure, which the standard level
already covers, while making every report slower. We will revisit this for the
customer-managed-keys tier if customers ask for it. The data volume makes in-memory aggregation
feasible.

**Field encryption mechanics**
- Mark properties in the domain with `[Sensitive]`.
- An EF Core value converter turns them into `bytea` with the format
  `version (1 byte) ‖ key version (4) ‖ nonce (12) ‖ ciphertext ‖ tag (16)`, using AES-256-GCM.
- Associated data is `company_id ‖ table ‖ column`, so a ciphertext copied to another tenant or
  column fails to decrypt.
- The converter gets the tenant's key ring through an ambient, request-scoped holder set by
  `TenantMiddleware`. Background jobs set it explicitly.
- **Search over encrypted text.** The journal list currently searches descriptions with
  `LIKE` (`JournalService.ListAsync`). For encrypted columns it changes to:
  - exact-match lookups via a **blind index** (HMAC-SHA-256 of the normalised value with a
    per-tenant index key) for fields such as partner IČO or invoice number;
  - free-text search done in memory over the selected fiscal year (thousands of rows, fast enough).

**Rotation, revocation and deletion**
- **DEK rotation.** A new version is used for new writes; a background job re-encrypts old rows.
  This runs yearly or on demand.
- **KEK rotation.** Only re-wraps the DEKs; no data is re-encrypted.
- **Customer revocation.** The customer disables their key, so unwraps fail. Within the cache
  lifetime the tenant's API calls return `423 Locked` with code `tenant.key_unavailable`, and the
  portal shows an explanatory page. Re-enabling the key restores access with no data loss.
- **Crypto-shredding.** When a client leaves:
  1. They export their data.
  2. The agreed retention period ends.
  3. Their wrapped DEKs are destroyed.

  Encrypted fields in any remaining backups become permanently unreadable.

**Customer-managed keys onboarding**
1. The customer creates a key in their KMS (we document AWS, Azure, Google and Vault).
2. They grant our service identity the right to wrap and unwrap with that key, and nothing else.
3. In the portal (*Security → Encryption keys*), a company admin enters the key reference. We
   verify it with a test wrap and unwrap, and re-wrap the current DEKs.
4. From then on every unwrap appears in the customer's own KMS audit log.

### 3. Dedicated and self-hosted deployments

- **Dedicated (we operate it).** A separate database cluster, separate keys and a separate host
  deployment for one customer. Optionally it runs in the customer's own cloud subscription and EU
  region.
- **Self-hosted (the customer operates it).** We ship:
  - container images for each host (`ErpMini.Host`, standalone module hosts, the portal);
  - a Helm chart and a docker-compose reference setup;
  - a migration command (`ErpMini.Host migrate`) and versioned upgrade notes;
  - the local or Vault key provider, so no dependency on our cloud services remains;
  - **OIDC integration** with the customer's identity provider (Entra ID, Keycloak, …).
    Platform identity becomes one possible token issuer; module hosts accept any configured
    issuer and map its users to company memberships.
  - opt-in telemetry containing no business data.
- Requirements this puts on the codebase:
  - Every external dependency (KMS, email, object storage, e-invoicing gateway) sits behind an
    interface with a self-hostable implementation.
  - No feature may assume multi-tenancy across customers.

## Consequences

**Positive**
- Every client gets database-enforced isolation, encryption, a tamper-evident audit trail and
  a visible access log from day one.
- Sensitive personal and business text is encrypted per tenant. Leaving the service ends with
  cryptographic deletion.
- Larger or regulated clients can choose customer-managed keys or their own instance without a
  separate product line.
- No end-user key management, so forgotten passwords never destroy accounting records.

**Negative**
- More moving parts: a KMS dependency, key caching, rotation jobs, RLS policies in every migration.
- Free-text search over encrypted fields becomes in-memory or exact-match only.
- KMS calls add latency on cold cache and some cost per tenant.
- Revoked or unavailable keys make a tenant's service unavailable by design. Support must
  understand that state.
- Self-hosting means supporting versions we don't run ourselves.

## Implementation plan

| Phase | When | Scope |
| --- | --- | --- |
| 1 | Before the first external client | TLS everywhere and `VerifyFull`; encrypted volumes and backups; RLS plus separate DB roles; asymmetric JWT with JWKS; hash chain on posted entries plus the integrity endpoint; `audit_events`; support-access grants; break-glass procedure; client-visible access log |
| 2 | With the first module that holds personal data (payroll / CRM), or earlier | Key ring and KMS abstraction; `tenant_keys`; `[Sensitive]` field encryption; blind indexes; crypto-shredding on offboarding |
| 3 | First customer asking for it | Customer-managed keys: onboarding UI, revocation handling (`tenant.key_unavailable`), customer documentation |
| 4 | First large customer | Dedicated deployments; self-hosted packaging (images, Helm, OIDC, migrate command) |

Code touchpoints:
- `BuildingBlocks/ErpMini.Infrastructure`: `Persistence/ModuleDbContext.cs` (RLS interceptor,
  sensitive-field converters), `Tenancy/TenantMiddleware`, new `Security/` folder, `Auth/` (JWKS).
- `Platform/ErpMini.Platform.Identity`: `tenant_keys`, support grants, access log, asymmetric
  signing.
- `Modules/Accounting`: hash chain in `JournalEntry.Post`, integrity endpoint, `[Sensitive]` on
  descriptions, line texts and external references, search change in `JournalService`.

## Later options

- **Confidential computing (option 3).** Running API hosts inside attested enclaves (AMD
  SEV-SNP / Intel TDX) would make data invisible to the operator while keeping server-side logic.
  This design is compatible with it: enclave hosts would unwrap DEKs only after attestation.
  Revisit if a customer requires operator-blindness without self-hosting.
- **End-to-end encryption (option 5).** Rejected for accounting and payroll. It may still suit
  individual DMS documents marked "private", where the server only stores files.

## Open questions

1. Hosting provider and KMS (AWS, Azure, Google, or EU providers like Hetzner/OVH with Vault).
   This decides the first `IKeyEncryptionProvider` implementation.
2. Should every break-glass access notify the tenant immediately, or only after the incident is
   resolved (for security incidents)?
3. The exact list of sensitive fields per module. It needs a short review with a GDPR advisor
   for payroll and HR.
4. Retention after offboarding before crypto-shredding (legal retention lies with the client;
   do we offer paid archival?).
5. Pricing and packaging of the customer-managed-keys and dedicated tiers.
