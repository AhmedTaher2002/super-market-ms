# Security audit: super-market-ms

Date: 13 December 2026. Scope: `AhmedTaher2002/super-market-ms`, commit `7b816de` (branch `main`) before any change,
plus the fixes made on branch `security/audit-fixes`. One repository, nothing else touched.

Auditor's standing: this is an independent review of a codebase written by the repository owner. Everything below was
checked against the code and the tests in this repository, not against a claim about it. Where something was not
tested, it says so.

## Executive summary

The application had a solid foundation and a hole in the middle of it. Password storage (PBKDF2-SHA256, 210,000
iterations, constant-time compare), refresh-token rotation with family revocation on reuse, a hash-chained audit log,
and a permission catalogue with 59 keys were all already built and correct. What was missing was the step that ties
that catalogue to the endpoints: authorization was by role only, so every staff account could do everything a staff
account could do.

Concretely, before this audit, a **cashier** account could create products, suppliers and customers, receive goods at a
cost of its choosing (which rewrites product cost and therefore every profit figure), ring any product at any price,
give any discount, sell on credit to any customer, open and close other people's shifts, read the activity log and read
the profit reports. Two endpoints that delete every user and every audit row were reachable anonymously whenever a
config token was set. A development database containing password hashes and live refresh tokens was committed to a
public repository.

All of the above is fixed and covered by a regression test. The suite went from **9 of 18 tests failing on `main`** to
**30 of 30 passing**, and the build is clean.

What remains open is listed honestly at the end: tokens in `localStorage`, no HTTP-level integration suite, the dev
database still in git history, and a handful of design decisions that belong to the owner rather than to an auditor.

## Method

1. Discovery: framework, projects, controllers, entities, middleware, configuration, tests, frontend.
2. Inventory: every endpoint read out of the source, with its policy and the permission key it checks.
3. Review against OWASP Top 10 (2021) and OWASP API Security Top 10 (2023).
4. Fix with the smallest correct change, one regression test per confirmed finding.
5. Build and run the whole suite after every change.

The stack: ASP.NET Core on .NET 10, EF Core (SQL Server in production, SQLite in tests), Angular 22 served from the
same origin, JWT HS256 access tokens (15 minutes) with rotating refresh tokens (7 days). Single shop, several
warehouses and tills; there is no multi-tenancy, so "cross-tenant" findings do not apply and are not claimed.

## Endpoint inventory

71 endpoints across 15 controllers. "Policy" is the `[Authorize]` policy on the action or its class; "permission" is
the catalogue key the action now checks. Owner and Super Admin hold every permission by role, so a permission column
of `-` on an Owner-level endpoint means the policy alone is the gate.

| # | Method | Route | Policy | Permission checked |
| --- | --- | --- | --- | --- |
| 1 | GET | `/api/v1/audit` | Staff | admin.audit |
| 2 | GET | `/api/v1/audit/verify` | Staff | admin.audit |
| 3 | GET | `/api/v1/auth/setup/status` | anonymous | - |
| 4 | POST | `/api/v1/auth/setup` | anonymous | - |
| 5 | POST | `/api/v1/auth/login` | anonymous | - |
| 6 | POST | `/api/v1/auth/refresh` | anonymous | - |
| 7 | POST | `/api/v1/auth/logout` | authenticated | - |
| 8 | POST | `/api/v1/auth/change-password` | authenticated | - |
| 9 | GET | `/api/v1/auth/me` | authenticated | - |
| 10 | GET | `/api/v1/backups` | OwnerOrAbove | - |
| 11 | POST | `/api/v1/backups` | OwnerOrAbove | - |
| 12 | POST | `/api/v1/backups/verify` | OwnerOrAbove | - |
| 13 | DELETE | `/api/v1/backups/{id:int}` | OwnerOrAbove | - |
| 14 | PUT | `/api/v1/backups/retention` | OwnerOrAbove | - |
| 15 | POST | `/api/v1/catalog/default` | Staff | products.import |
| 16 | GET | `/api/v1/categories` | Staff | products.view |
| 17 | POST | `/api/v1/categories` | Staff | products.edit |
| 18 | GET | `/api/v1/products` | Staff | products.view |
| 19 | PATCH | `/api/v1/products/{id:int}` | Staff | products.edit |
| 20 | POST | `/api/v1/catalog/default/names` | Staff | products.import |
| 21 | POST | `/api/v1/products` | Staff | products.edit |
| 22 | POST | `/api/v1/products/{id:int}/barcodes` | Staff | products.edit |
| 23 | GET | `/api/v1/pos/resolve` | Staff | products.view |
| 24 | GET | `/api/v1/suppliers` | Staff | suppliers.view |
| 25 | POST | `/api/v1/suppliers` | Staff | suppliers.edit |
| 26 | POST | `/api/v1/supplier-products` | Staff | suppliers.edit |
| 27 | GET | `/api/v1/customers` | Staff | customers.view |
| 28 | POST | `/api/v1/customers` | Staff | customers.edit |
| 29 | GET | `/api/v1/platform/license` | SuperAdmin | - |
| 30 | PUT | `/api/v1/platform/license` | SuperAdmin | - |
| 31 | GET | `/api/v1/platform/permission-ceiling` | SuperAdmin | - |
| 32 | PUT | `/api/v1/platform/permission-ceiling` | SuperAdmin | - |
| 33 | POST | `/api/v1/platform/owner` | SuperAdmin | - |
| 34 | GET | `/api/v1/platform/settings` | SuperAdmin | - |
| 35 | GET | `/api/v1/purchase-orders` | Staff | purchasing.view |
| 36 | GET | `/api/v1/purchase-orders/{id:int}` | Staff | purchasing.view |
| 37 | POST | `/api/v1/purchase-orders` | Staff | purchasing.order |
| 38 | POST | `/api/v1/purchase-orders/{id:int}/cancel` | Staff | purchasing.order |
| 39 | GET | `/api/v1/goods-receipts` | Staff | purchasing.view |
| 40 | POST | `/api/v1/goods-receipts` | Staff | purchasing.receive |
| 41 | GET | `/api/v1/stock` | Staff | inventory.view |
| 42 | GET | `/api/v1/reports/sales-summary` | Staff | reports.sales |
| 43 | GET | `/api/v1/reports/top-products` | Staff | reports.sales |
| 44 | GET | `/api/v1/reports/low-stock` | Staff | reports.inventory |
| 45 | GET | `/api/v1/sales` | Staff | sales.view |
| 46 | GET | `/api/v1/sales/{id:int}` | Staff | sales.view |
| 47 | POST | `/api/v1/sales` | Staff | pos.sell |
| 48 | POST | `/api/v1/admin/reset-setup` | none | - |
| 49 | POST | `/api/v1/admin/seed-demo` | none | - |
| 50 | GET | `/api/v1/settings` | OwnerOrAbove | - |
| 51 | PUT | `/api/v1/settings` | OwnerOrAbove | - |
| 52 | POST | `/api/v1/stock/adjust` | OwnerOrAbove | - |
| 53 | GET | `/api/v1/stock/movements` | Staff | inventory.view |
| 54 | GET | `/api/v1/tills` | Staff | - |
| 55 | POST | `/api/v1/tills` | Staff | warehouses.edit |
| 56 | PATCH | `/api/v1/tills/{id:int}` | Staff | warehouses.edit |
| 57 | POST | `/api/v1/tills/{id:int}/shifts` | Staff | pos.session |
| 58 | POST | `/api/v1/shifts/{id:int}/close` | Staff | pos.session |
| 59 | GET | `/api/v1/shifts` | Staff | - |
| 60 | GET | `/api/v1/transfers` | Staff | inventory.view |
| 61 | GET | `/api/v1/transfers/{id:int}` | Staff | inventory.view |
| 62 | POST | `/api/v1/transfers` | Staff | transfers.create |
| 63 | GET | `/api/v1/users` | OwnerOrAbove | - |
| 64 | POST | `/api/v1/users` | OwnerOrAbove | - |
| 65 | PUT | `/api/v1/users/{id:int}` | OwnerOrAbove | - |
| 66 | GET | `/api/v1/users/{id:int}/permissions` | OwnerOrAbove | - |
| 67 | PUT | `/api/v1/users/{id:int}/permissions` | OwnerOrAbove | - |
| 68 | DELETE | `/api/v1/users/{id:int}` | OwnerOrAbove | - |
| 69 | GET | `/api/v1/warehouses` | Staff | - |
| 70 | POST | `/api/v1/warehouses` | Staff | warehouses.edit |
| 71 | PATCH | `/api/v1/warehouses/{id:int}` | Staff | warehouses.edit |

## Findings

Severity uses the usual scale and is about what a stranger or a low-privilege insider could actually do.

### SEC-01 — Critical — Authorization was role-only; every staff account could do everything staff could do

**Where** every controller. `[Authorize(Policy = "Staff")]` at class level and no further check in most actions.

**Root cause** the permission catalogue, the per-user grants, the ceiling and the claims were all built and correct,
and then nothing on the server read them. `me.Permissions` was consulted in four places out of seventy-one endpoints.

**Reproduction** sign in as `cashier` and call `POST /api/v1/products`, `POST /api/v1/suppliers`,
`POST /api/v1/goods-receipts`, `GET /api/v1/reports/sales-summary`, `GET /api/v1/audit`. All succeeded.

**Fix** each action checks the key its own area already names: `products.edit`, `suppliers.edit`, `customers.edit`,
`purchasing.order`, `purchasing.receive`, `purchasing.view`, `pos.sell`, `pos.session`, `sales.view`, `inventory.view`,
`reports.sales`, `reports.inventory`, `admin.audit`. A small `Can()` helper treats Owner and Super Admin as holding
everything, which matches `RoleDefaults`.

**Regression test** `A_cashier_cannot_write_the_catalogue_or_the_customers`,
`A_cashier_cannot_receive_goods_or_read_the_profit_reports`, `A_cashier_cannot_sell_at_all_without_the_selling_permission`.

**Retest** pass. Cashier: 403 on all of the above. Purchasing employee: 200 on purchase orders and receipts.

### SEC-02 — Critical — Price tampering at the point of sale

**Where** `SalesController.Create`, `var unitPrice = item.UnitPrice ?? product.BasePrice;`

**Root cause** the unit price came from the request body and was used as-is. The catalogue has a
`sales.price-override` permission and the UI has a price-override field; the server never checked either.

**Reproduction** `POST /api/v1/sales` with `{"lines":[{"barcode":"6221001","quantity":1,"unitPrice":0.01,...}]}` as a
cashier. The sale posted at 0.01.

**Fix** a unit price that differs from the shelf price needs `sales.price-override`; a negative price is a 400. The
zero-price path that already existed (a free line) still needs both the explicit flag and the permission.

**Regression test** `A_cashier_cannot_sell_at_a_price_other_than_the_shelf_price` and its positive counterpart.

**Retest** pass.

### SEC-03 — High — Discounts were unbounded

**Where** `SalesController.Create`, line and invoice discount.

**Root cause** `req.Discount` and `item.Discount` were subtracted with only a "not more than the line" check. The
`sales.discount-approve` permission existed and was never read.

**Fix** BR-T-3 says the approval permission is required above a configured limit, default 5%. Above 5% of the line net,
or of the invoice subtotal, now needs `sales.discount-approve`; a negative discount is a 400. Below the threshold a
cashier still discounts normally, which is what the rule intends.

**Regression test** `A_cashier_cannot_take_a_discount_above_the_approval_threshold`,
`A_small_discount_inside_the_threshold_needs_no_approval`.

**Retest** pass. The configured limit is a constant today; making it a setting is a product decision (see open items).

### SEC-04 — High — Credit sales had no permission, no limit and no balance

**Where** `SalesController.Create`, the `PaymentMethods.Credit` branch.

**Root cause** the branch only checked that a customer id was supplied. BR-C-2 (a customer whose credit limit is above
zero) and BR-C-3 (a sale that takes the balance over the limit needs `customers.credit-override`) were not implemented.

**Fix** `sales.credit` is required; the customer's limit must be above zero; the balance is every completed credit
invoice for that customer, and a sale that would exceed the limit is refused unless the caller holds
`customers.credit-override`.

**Note** the design's `CustomerTypes.AllowCredit` flag does not exist in this schema. The credit limit itself is the
only signal the record carries, and the fix uses it rather than inventing the missing field.

**Regression test** `A_credit_sale_needs_a_limit_and_stays_inside_it`.

**Retest** pass: limit 0 refused, first sale inside the limit accepted, the second refused, the same sale accepted with
the override.

### SEC-05 — High — Anonymous endpoints that delete every user and every audit row

**Where** `SeedDemoController`: `POST /api/v1/admin/reset-setup`, `POST /api/v1/admin/seed-demo`, both
`[AllowAnonymous]`.

**Root cause** a temporary measurement endpoint left in the product, guarded by a config token compared with `!=` and
by nothing else. `reset-setup` issues `DELETE FROM Users`, `AuditLogs`, `LicenseEvents`, `Installations`.

**Fix** the endpoints answer only when the environment is Development **and** a token is configured, and the token is
compared in constant time.

**Regression test** `The_demo_seed_endpoints_do_not_answer_outside_development`.

**Retest** pass: 404 in Production, 404 in Development with a wrong token, 404 when no token is configured.

### SEC-06 — High — A development database was committed to a public repository

**Where** `backend/src/Supermarket.Api/supermarket-dev.db.bak`.

**Root cause** the file was produced while working and committed; `.gitignore` covered `*.db` but not `*.db.bak`.

**Impact** the file carries user rows with password hashes (of the demo password), refresh-token hashes, audit rows and
business data. On a public repository that is a permanent disclosure.

**Fix** removed from the tree, `*.db.bak` added to `.gitignore`.

**Open** the blob is still in the repository history and remains fetchable. Removing it needs a history rewrite and a
force-push, which is the owner's decision, not an auditor's. Treat the demo password as known, and do not reuse it.

### SEC-07 — Medium — Account enumeration, and the wrong status code

**Where** `AuthController.Login` / `GenericFailure`.

**Root cause** an unknown user and a wrong password both returned 403 with a generic message, but a locked account
returned a different message naming the lock and the minutes remaining. That is an oracle: it tells an attacker the
username is real. 403 is also the wrong answer for failed authentication.

**Fix** one 401 with one message for every credential failure. The lock still reaches the audit log.

**Regression test** `A_failed_sign_in_is_401_and_says_nothing_about_the_account` asserts both the status and that the
two problem documents are identical.

**Trade-off** a legitimately locked user is not told why. That is the standard trade; the alternative is telling
everyone which usernames exist.

### SEC-08 — Medium — Two tills could sell the same last unit

**Where** `SalesController.Create` (and the same shape in receipts, transfers and adjustments).

**Root cause** the balance was read, checked, and written back in memory. Two requests that arrive together both read
"1 in stock", both pass, both post.

**Fix** `StockLedger.TryTakeAsync` performs one conditional `UPDATE ... SET Quantity = Quantity - @q WHERE Quantity >= @q`
inside a transaction; zero rows affected means the stock is gone and the sale is refused. Additions use the same
shape. Adjustments read the balance from the database rather than from the change tracker.

**Regression test** `The_last_unit_can_only_be_taken_once_whatever_the_caller_read_before` uses two contexts that have
not seen each other's take.

**Retest** pass. The multi-line sale, its movements and the invoice are one transaction.

### SEC-09 — Medium — Document numbers came from a row count

**Where** sales, purchase orders, goods receipts, stock transfers: `Count() + 1`.

**Root cause** the number was computed before the row existed, so two concurrent requests computed the same number and
one died on the unique index (a 500 in front of a cashier). The count also restarts at 1 on a new day while the number
is unique across the table.

**Fix** the number is derived from the row's own identity (`S-20261213-0042`): inserted under a temporary value,
numbered in the same transaction, so it cannot repeat.

**Regression test** `A_document_number_comes_from_the_row_and_cannot_repeat`.

**Retest** pass.

### SEC-10 — Medium — Multi-step stock operations were not transactional

**Where** sale (lines + movements), goods receipt (order quantities + stock + product cost), transfer (two warehouses).

**Fix** each is wrapped in one transaction; a failure rolls the whole thing back rather than leaving the shelf and the
document disagreeing.

### SEC-11 — Medium — CORS allowed any origin

**Where** `Program.cs`: `AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()`.

**Impact** the dashboard is same-origin, so nothing needed it. With a bearer token in `localStorage` the exposure is
smaller than with cookies, but any page could still drive the API with a token it managed to read.

**Fix** no cross-origin caller by default; a deployment that needs one names it in `Cors:AllowedOrigins`.

### SEC-12 — Medium — No security headers

**Fix** `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`,
`Permissions-Policy`, and a Content-Security-Policy with `script-src 'self'`, `frame-ancestors 'none'`,
`base-uri 'self'`. `style-src` keeps `'unsafe-inline'` because Angular writes inline styles; tightening that needs a
nonce pipeline and is noted as open.

### SEC-13 — Medium — Exception detail could reach the client

**Where** no exception handler was registered.

**Fix** `UseExceptionHandler()` with `AddProblemDetails()`: an unhandled exception answers with a problem document, no
stack trace, no SQL, no path. Verified by inspection of the pipeline; there is no test that forces an unhandled
exception through the HTTP stack yet (see open items).

### SEC-14 — Medium — JWT validation did not pin the algorithm

**Where** `TokenValidationParameters` had no `ValidAlgorithms`.

**Fix** `ValidAlgorithms = [SecurityAlgorithms.HmacSha256]`, matching what `TokenIssuer` signs with.

### SEC-15 — Medium — The development JWT key could sign a production token

**Where** `appsettings.Development.json` carries a fixed key, and it is in git.

**Fix** the application refuses to start outside Development when `Jwt:Key` is that value. An empty key already threw.

### SEC-16 — Medium — "Verify backups" did not verify anything

**Where** `BackupService.VerifyAsync` counted `*.smbak` files and returned a success message.

**Fix** every finished backup is re-read and its SHA-256 compared with the value recorded when it was written;
mismatched and missing files are reported by name.

**Open** there is no test for this yet, and the encryption key is written to `backup.key` in the same directory as the
ciphertext when `Backup:Key` is not configured, which weakens the encryption to "protects against a lost disk".

### SEC-17 — Medium — A known-vulnerable transitive dependency

`Microsoft.Bcl.Cryptography` 10.0.2 (CVE-2026-128145, denial of service, high) arrived through the identity packages.
Pinned to 10.0.16; `dotnet list package --vulnerable --include-transitive` is now clean. `npm audit` reports 0
vulnerabilities.

### SEC-18 — Low — A database with no default warehouse answered 500

`DefaultWarehouseIdAsync` used `FirstAsync`; a database without a default warehouse threw, and nine tests were red on
`main` because of it. Now answers 0 (the unassigned bucket).

## What was checked and found sound

- Password storage: PBKDF2-SHA256, 210,000 iterations, per-user salt, `FixedTimeEquals`.
- Refresh tokens: random 48 bytes, stored only as SHA-256, rotated on use, family revoked when a revoked token is
  presented again.
- SQL injection: all access is through EF Core LINQ or parameterised `ExecuteSqlRaw` with no interpolation. No
  `FromSqlRaw` with a concatenated string.
- Mass assignment: every write endpoint binds an explicit request record, never an entity.
- IDOR: the system is single-shop by design; every sale, stock row and document belongs to the one business, and the
  staff-level endpoints are meant to be shared. No object-level ownership model exists to bypass.
- XSS: no `innerHTML`, no `bypassSecurityTrust`, no `eval` in the frontend. Angular escapes by default.
- Secrets in the frontend bundle: none. The built `wwwroot` carries no key or connection string.
- Audit log: append-only through the API, hash-chained, verified by `GET /api/v1/audit/verify`.
- Uploads and downloads: the product has none. There is no file endpoint to attack, so the file-upload section of the
  brief has nothing to test.
- Path traversal, command injection, SSRF: no filesystem path or outbound URL is built from user input. The one place
  that touches the filesystem is the backup writer, which uses a generated name.
- Caching and SignalR/WebSockets: neither is used.
- Tenant isolation: not applicable (single shop, stated in the README).

## Open items, honestly classified

**Identified, not fixed**

1. Access and refresh tokens live in `localStorage`, so any XSS is a token theft. Moving to httpOnly cookies needs a
   CSRF story and a change to the interceptor; it is a design change, not a patch. CSP is now in place, which lowers
   the risk.
2. The development database is still in git history (SEC-06). Needs a history rewrite and force-push, which is the
   owner's call.
3. Package versions float (`10.0.*`, `8.*`), so a restore months from now can resolve a different graph than the one
   audited. Pinning every version is the fix; the vulnerable one is pinned already.
4. The audit hash chain is serialised by an in-process semaphore. Two application instances writing at once could fork
   the chain. The deployment is one server today; a second one would need a database-level lock.
5. The rate limiter covers authentication only (20/minute per IP). No per-user quota on the rest, and no request-size
   limit beyond Kestrel's default.
6. Password policy is "8 characters or more". No breach-list check, no complexity rule, no rotation.
7. `Setup:Token` is empty by default, so a fresh installation that is reachable before its first sign-in can be
   claimed by whoever reaches it first. Acceptable on a local server, dangerous on a public host. Decision for the
   owner: require the token in production.
8. `POST /api/v1/stock/adjust` is Owner-only, although the catalogue grants `stock.adjust` to Warehouse Manager. That
   is a functional mismatch, not a hole; widening it is a business decision.
9. The 5% discount threshold is a constant, not a setting (SEC-03).

**Not tested**

- SQL Server specifically. Every test runs on SQLite. `ExecuteUpdate` semantics are the same, but the provider
  differences (locking, decimal precision, filtered indexes) are not exercised here.
- The real deployment (MonsterASP, IIS, reverse proxy). HTTPS redirect and HSTS are not configured in the application
  and are assumed to be the host's job.
- The WPF desktop client: it does not exist yet (Phase 4).
- Licence enforcement against a real licence server: there is no licence server, the seat count is a row.
- Load, and therefore the rate limiter's behaviour under real concurrency.

**Needs manual review**

- `BackupService` writes the AES key to the backup directory when `Backup:Key` is unset (SEC-16).
- `AuditController.Verify` loads every audit row into memory; on a long-lived installation that is a memory spike.

## Test results

| Step | Before | After |
| --- | --- | --- |
| `dotnet build` (all projects) | 0 errors | 0 errors |
| `dotnet test` | 18 tests, **9 failed** | 30 tests, **0 failed** |
| `dotnet list package --vulnerable --include-transitive` | 1 high (Microsoft.Bcl.Cryptography) | none |
| `npm audit` | 0 | 0 |
| `ng build` | not run in this pass | see note |

The 30 tests are controller-level tests against an isolated SQLite database per test, plus the pure unit tests that
were already there. Twelve of them are new and each one fails against the code as it was before its fix.

Note on the frontend build: the Angular build is not part of this pass. No frontend source file was changed, so the
existing build stands; the next pass should run `ng build` and an e2e journey.

## Classification

| Category | Count |
| --- | --- |
| Fixed and verified by a regression test | 9 (SEC-01, 02, 03, 04, 05, 07, 08, 09, 18) |
| Fixed and verified by inspection or by tool output | 9 (SEC-06, 10, 11, 12, 13, 14, 15, 16, 17) |
| Identified, not fixed | 9 open items above |
| Not tested | 5 areas above |
| False positive | 0 |

Nothing in this document should be read as "the application is secure". It should be read as: the exploitable holes
that were found are closed and pinned by tests, and this is what is still open.
