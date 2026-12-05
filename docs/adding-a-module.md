# Adding a module

Example: `Inventory`.

## Backend

1. Create the projects under `backend/src/Modules/Inventory/`:
   `ErpMini.Inventory.{Domain,Application,Infrastructure,Api,Contracts}` (class libraries).
   - Domain references `SharedKernel` only.
   - Infrastructure references `ErpMini.Infrastructure`.
   - Api references `Microsoft.AspNetCore.App` through a `FrameworkReference`.
2. Add `InventoryDbContext : ModuleDbContext` with `Schema => "inventory"`. Tenant-owned
   entities implement `ITenantOwned`; the filter is added automatically.
3. Declare permissions in `ErpMini.Inventory.Contracts` (`[PermissionSet("inventory")]`) and use
   `.RequirePermission(...)` on every endpoint.
4. Expose `AddInventoryModule` / `MapInventoryEndpoints` / `MigrateInventoryAsync`, and call them
   from `ErpMini.Host`. For a standalone deployment, copy `ErpMini.Accounting.Host`.
5. Generate the migration:
   `dotnet ef migrations add Initial -p src/Modules/Inventory/ErpMini.Inventory.Infrastructure -s src/Hosts/ErpMini.Host -c InventoryDbContext -o Persistence/Migrations`
6. To post to accounting, reference `ErpMini.Accounting.Contracts` only, and call
   `IJournalPostingApi.PostAsync` with an `ExternalReference` such as `inventory:receipt/123`.
   To let users choose how a document is posted, list templates with
   `IPostingTemplateApi.ListForAgendaAsync` and build the lines with `ApplyAsync`.
7. Extend `ErpMini.ArchitectureTests` with the new module's boundaries.

## Frontend

1. Create `frontend/packages/module-inventory` (copy `module-accounting`'s `package.json`,
   `tsconfig.json` and `eslint.config.mjs`).
2. Add `messages/sk.json` and `messages/en.json` under an `inventory` namespace. Error codes go
   under `errors.inventory.*`.
3. Export the screens and an `inventoryNavigation` list.
4. In `apps/portal`:
   - add the package to `package.json` and `transpilePackages`;
   - import its messages in `src/i18n/request.ts`;
   - add it to `src/modules.ts`;
   - add thin route files under `src/app/[locale]/(app)/inventory/`.
5. Run `pnpm gen:api` with the API running to refresh the typed client.
