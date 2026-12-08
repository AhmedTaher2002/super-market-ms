# Architecture

**Project:** Enterprise Supermarket Management System
**Phase:** 1 (design). No application code exists yet.
**Companion documents:** `SRS.md`, `DATABASE_DESIGN.md`, `API_SPECIFICATION.md`, `BUSINESS_RULES.md`, `DEVELOPMENT_ROADMAP.md`

## 1. Shape of the system

A modular monolith behind one API, two clients, one database, on the shop's own network.

```
        +---------------------+        +-------------------------+
        | Windows POS (WPF)   |        | Angular web dashboard   |
        | terminal 1..n       |        | owner, managers, office |
        | local SQLite shadow |        | browser                 |
        +----------+----------+        +------------+------------+
                   | HTTPS/HTTP on LAN               |
                   +----------------+----------------+
                                    |
                        +-----------v------------+
                        |  Supermarket.Api       |
                        |  (ASP.NET Core, .NET 10)|
                        |  auth, RBAC, validation|
                        |  SignalR, health       |
                        +-----------+------------+
                                    |
                    +---------------+----------------+
                    |                                |
        +-----------v-----------+        +-----------v-----------+
        | Application (use cases)|        | Infrastructure        |
        | pricing, stock, sales  |        | EF Core, SQL Server   |
        | finance, reports       |        | jobs, backup, devices |
        +-----------+-----------+        +-----------+-----------+
                    |                                |
                +---v--------------------------------v---+
                |              Domain                    |
                |  entities, rules, value objects        |
                +----------------------------------------+
                                    |
                        +-----------v------------+
                        |  SQL Server database   |
                        |  one business, no      |
                        |  tenant column         |
                        +------------------------+
```

Two rules that shape everything else:

1. **One set of business rules.** The desktop client calls the same endpoints and never computes a price, a tax, a credit decision or a stock movement itself. What it does compute locally is limited to cart arithmetic for display, and that arithmetic is re-checked by the server on submit.
2. **No internet dependency.** Everything except cloud backup, remote support and the tax authority adapter works on the LAN.

## 2. Solution layout

Mirrors the Pharmacy repository (`AhmedTaher2002/Enterprise-Pharmacy-MS`), because the owner asked for one stack and one set of conventions across his systems.

```
super-market-ms/
  backend/
    Supermarket.sln
    Directory.Build.props            # Nullable, ImplicitUsings, LangVersion latest
    src/
      Supermarket.Domain/            # entities, rules, value objects, no framework refs
      Supermarket.Application/       # use cases, validators, DTOs, ports
      Supermarket.Infrastructure/    # EF Core, migrations, jobs, backup, device adapters
      Supermarket.Api/               # controllers, middleware, security, startup
    tests/
      Supermarket.Tests/             # xUnit unit + HTTP integration tests
      Supermarket.ArchitectureTests/ # layer dependency rules
  contracts/
    Supermarket.Contracts/           # request/response records shared by Api and the WPF client
  desktop/
    Supermarket.Pos/                 # WPF client (MVVM)
    Supermarket.Pos.Tests/           # ViewModel and service tests
  frontend/                          # Angular 22 standalone app
  docs/
  deploy/                            # compose files, host notes, installer scripts
```

`Supermarket.Contracts` is the one addition to the Pharmacy layout. It exists because the desktop client needs the same DTO shapes as the web client, and duplicating them is how desktop and server drift apart. It holds records and enums only, no logic.

## 3. Layering

- `Domain`: entities under `Entities/<Module>/`, pure rules under `Rules/` (pricing precedence, unit conversion, FEFO allocation, stock guards, credit rules). No EF Core, no ASP.NET, no I/O.
- `Application`: `Features/<Module>/` with one command or query per file pair plus a FluentValidation validator. Handlers talk to the database through an `ISupermarketDbContext` port that exposes EF Core `DbSet`s. This is the same deliberate deviation the Pharmacy made: Application references EF Core so handlers can compose queries, while Domain stays clean.
- `Infrastructure`: `SupermarketDb`, one configuration class per entity, migrations, seeders, background jobs, backup services, device adapters, the tax adapter.
- `Api`: thin controllers that read the current user, call the dispatcher, and return a mapped result.

Dependency rule enforced by a test: Domain depends on nothing, Application not on Infrastructure, Api not on Infrastructure types directly except composition root.

**MediatR is not used.** The Pharmacy already runs a small in-house dispatcher (`Dispatcher.Send` / `Dispatcher.Query`), and a second pattern in a second project would cost more than it saves. CQRS is applied where it pays: writes are commands with validators and one transaction; reads are projections, some of them Dapper for report queries.

**Results, not exceptions, for expected failure.** Handlers return `Result`/`Result<T>`; a global handler maps exceptions to RFC 7807 problem responses with a stable `code` and an Arabic `message`. Expected business refusals (insufficient stock, credit exceeded, invalid transfer state) are results with a code, not stack traces.

## 4. Transactions, concurrency and integrity

- **One sale is one transaction.** Validation, price resolution, invoice and lines, payments, stock movements, balance updates, journal lines, cash movements and the audit row commit together or not at all.
- **Guarded stock updates.** A balance is decremented with a conditional update (`UPDATE ... SET quantity = quantity - @q WHERE warehouse_id=@w AND product_id=@p AND quantity >= @q`). Zero rows affected means someone else took the stock: the handler retries the allocation up to 3 times, then returns 409 with the product and the remaining quantity. No read-then-write on stock, ever.
- **Optimistic concurrency** on mutable master data (products, customers, warehouses, users) through a `rowversion` column; a stale edit returns 409 and the UI reloads.
- **Serialised document numbers** through a `DocumentSequence` table per (document type, terminal or warehouse, period), incremented inside the same transaction with an `UPDLOCK` read. Gaps are acceptable; duplicates are not.
- **Idempotency.** Every create that can be retried (sale, return, payment, receipt, transfer ship/receive) accepts an `Idempotency-Key`. A unique index on (scope, key) makes the second attempt return the first result instead of posting twice. The desktop client generates the key before it sends and keeps it across retries, including across a crash.
- **Append-only documents.** Issued invoices, returns, receipts, movements and journal lines have no update or delete path in the API. Corrections are reversals with their own document.
- **Soft delete** only on master data (product, customer, supplier, user, warehouse), never on documents, and enforced by a global query filter.

## 5. Pricing

One `PricingEngine` in the Domain, called only by Application handlers. Input: product, unit, quantity, customer (optional), sales type, warehouse, date. Output: unit price, the rule that produced it, and the list of rules that were considered. That trace is stored on the invoice line, so a disputed price can be explained later without re-running history.

Precedence, from highest to lowest, is in `BUSINESS_RULES.md` (BR-P-1 to BR-P-9). The engine is pure and has a table-driven test suite; every precedence pair has a test.

## 6. Stock model

- Balance: one row per (warehouse, product), quantity in base units, `numeric(18,4)`, plus a value column for weighted average cost.
- Batch: optional per product, one row per (warehouse, product, batch number), with expiry and remaining quantity. FEFO allocates across batches; expired batches are never allocated.
- Ledger: `StockMovement` rows are the source of truth for history and reconciliation. The balance is a cache that must always equal the sum of movements for that warehouse and product; a nightly check compares them and reports drift instead of hiding it.
- In-transit: a transfer moves quantity out of the source balance and into an `InTransit` row keyed by the transfer, so business-wide stock is unchanged until receipt.

## 7. Offline and shadow mode (the hard part)

Three states for a terminal, and the design is honest about which are promised.

| State | Trigger | What works |
| --- | --- | --- |
| Online | Normal | Everything |
| Degraded | Internet down, server up | Everything except cloud backup, remote access, tax submission |
| Shadow | Local server unreachable | Sales from the local snapshot, printing, own session; no purchasing, no transfers, no reports |

### 7.1 What shadow mode is not

It is not "each terminal keeps selling and we sort it out later". That is how stock and money silently diverge. Shadow mode is a lease: the server gives a terminal the right to sell a bounded quantity of specific products, and the terminal cannot exceed that.

### 7.2 Lease protocol

1. While online, each terminal maintains a heartbeat (every 20 s). Reservations are **one shared pool per warehouse**, corrected in R1: the pool is a configured share of on-hand for the warehouse as a whole, and a terminal claims from it on demand and holds its claim only while its heartbeat is live. A per-terminal percentage never multiplied out, because 15% across 12 terminals was 180% of on-hand. Expired claims return to the pool on heartbeat expiry, and the sellable balance in the central database is what the pool draws from.
2. The terminal mirrors into its local SQLite database: product id, names, unit list with factors, barcodes, resolved prices per sales type, tax category, and the reserved quantity. This snapshot is versioned; a new version replaces it whole.
3. When the heartbeat fails for 60 s, the terminal enters shadow mode (if the owner enabled it) and shows a persistent banner with the time since the last sync.
4. In shadow mode the terminal sells only from its reservation, at snapshot prices. Tax and totals are computed with the same rules compiled into the shared library, and the line is written to a local outbox with an idempotency key and a terminal-local invoice number (`T03-000123`, from a range the server granted to that terminal).
5. If the reservation for a product runs out, that product is refused with "no reserved stock offline", not oversold.

### 7.3 Reconciliation

On reconnect the terminal drains its outbox oldest first:

- Each sale posts through the normal checkout handler with its original idempotency key. A duplicate key returns the stored result, so a retry after an unclear failure cannot double-post.
- The server compares the sale's warehouse and product quantities against current balances. Three outcomes:

| Case | Action |
| --- | --- |
| Enough stock, no conflict | Post normally, release the matching reservation |
| Stock was sold by another terminal in the meantime | Post the sale anyway (the customer already left with goods), allow the balance to go negative inside the reconciliation transaction, and write a `ReconciliationConflict` row plus a negative-stock alert |
| Product, price or unit changed since the snapshot | Post at the snapshot price (the customer paid it), write a conflict row stating the difference, and let a manager accept or adjust |

- The terminal stays in shadow mode until its queue is empty and the server confirms the reservation reset.
- A manager screen lists conflicts with the invoice, the difference and an action: accept, adjust stock with a reason, or open a return.
- Nothing in this path is automatic where money or stock ownership is disputed: the sale stands, the difference is surfaced.

### 7.4 Power loss and crashes

The POS writes each cart mutation to a local journal (`cart.journal` in the app data folder) before repainting. On start: a complete sale in the outbox is left alone and will sync; an incomplete cart is offered for restore or discard, and discarding writes a log line. A sale is only removed from the outbox after the server confirms it.

### 7.5 Owner decision

Shadow mode is off by default. The owner decides (D-6) whether terminals may sell with the server down at all. With it off, a terminal shows "server unreachable, sales paused" and the shop keeps selling on the terminals that still reach the server.

## 8. Desktop client (WPF)

- .NET 10 WPF, MVVM, no third-party UI framework. Styles are the same tokens as the web app, expressed as XAML resources generated from one JSON token file, so both clients change color together.
- Projects: `Supermarket.Pos` (views, view models, services), `Supermarket.Pos.Tests` (view model and service tests, no UI thread needed).
- Hardware behind interfaces: `IScannerSource`, `IReceiptPrinter`, `ILabelPrinter`, `ICashDrawer`, `IScale`, `ICustomerDisplay`. Each adapter is one class, chosen by configuration, with a test screen that prints a sample or reads a weight.
- Scanner input: a global keyboard hook at the window level that buffers fast keystrokes ending in Enter, so scanning works with no focused field. Manual search is a separate box.
- Local storage: SQLite for the snapshot, the outbox and the cart journal. Never the source of truth for anything the server has confirmed.
- Receipt rendering: an internal layout model rendered either to ESC/POS commands with Arabic code page 1256/864, or to a bitmap for printers that cannot shape Arabic. Both paths exist because cheap thermal printers vary; the receipt test screen prints the same sample through both.
- Updates: the client checks a version endpoint on the local server at start, downloads a signed package, and keeps the previous version for rollback if the new one fails to start twice.
- Honest limit: this build environment has no Windows, so the WPF app can be compiled and unit tested on a Windows CI runner, but its visual behaviour and hardware integration can only be verified on the owner's machine or the shop's.

## 9. Frontend conventions (Angular)

Taken from the Pharmacy repo, not invented:

- Angular 22.3, TypeScript 6.0, standalone components only, signals for state, `ChangeDetectionStrategy.OnPush` everywhere, `@if`/`@for` with `track`, lazy `loadComponent` routes.
- No component library and no Tailwind. The Pharmacy uses its own CSS variables and component styles (`styles.css`, `design-system.css`); the supermarket reuses the same token names and the same six palettes, light and dark, so the two products look like one family.
- Fonts Cairo (headings) and Tajawal (body), self-hosted for on-premise installs.
- i18n: Arabic source text as the key, through a `t` pipe and a `TranslateService`, with an English dictionary. Arabic mode is fully Arabic and mirrored; no leftover English (owner's standing rule).
- API access: `HttpClient` with functional interceptors for auth, refresh, errors and correlation id, one typed `*.api.ts` service per feature.
- Shell: header 58 px, sidebar 260 px pinned or icon rail, alternative top navigation, both driven by one typed `navigation.ts`; the same data feeds breadcrumbs, titles and route guards.
- Forms: typed reactive forms, one `app-field` wrapper, errors under the field, scroll to the first invalid field, dirty-form guard.
- Tables: server-side paging, sorting and filtering, sticky header, card layout on phones.
- Owner-specific rules from the Pharmacy build that carry over: sidebar pushes the content instead of overlaying it; the top bar stays on one line; the language, theme and font-size controls live in the user dropdown; print is an icon placed at the start edge in Arabic and the end edge in English; the account page is called "بيانات الحساب", not "الإعدادات".

## 10. Real-time and background work

- SignalR groups per warehouse and per role: new sale (dashboard counters), stock below minimum, transfer awaiting approval, backup finished, terminal offline. The client subscribes only to what its role can see.
- Background jobs (hosted services, no external scheduler in v1):
  - outbox processor (5 s tick): low-stock notifications, report cache invalidation, e-receipt submission queue;
  - backup scheduler (60 s tick): one run per scheduled slot, unique index on the slot;
  - balance versus ledger drift check (nightly);
  - reservation expiry (60 s): releases reservations from terminals that stopped heartbeating;
  - audit retention purge (daily), writing one audit row describing what was purged;
  - report rollup refresh (every 15 min for the dashboard's pre-aggregated day rows).

## 11. Backup and disaster recovery

The Pharmacy's backup design is proven and is carried over with the same shape, because it already handles the two hosting realities (a server you control, and shared hosting where SQL Server cannot write to your folder).

| Id | Requirement |
| --- | --- |
| FR-BKP-1 | Two modes: engine-native (`BACKUP DATABASE` for SQL Server) and logical (app-level streaming archive with a manifest, row counts and per-table SHA-256). |
| FR-BKP-2 | Settings in the UI: enabled, frequency (6 h, daily, 3 days, weekly, monthly), time of day, time zone, destinations, retention. |
| FR-BKP-3 | One run per scheduled slot, guaranteed by a unique index on the slot plus an in-process lock; a run interrupted by a crash is marked Failed on the next tick. |
| FR-BKP-4 | Destinations: local folder, optional network folder, optional cloud (Drive) with resumable upload and checksum verification. A failed remote copy marks the run PartiallySucceeded, never Failed when the local copy is good. |
| FR-BKP-5 | Encryption: AES-256-GCM in 1 MiB authenticated chunks, header authenticated; truncation, reordering or a wrong key fails decryption. |
| FR-BKP-6 | Key management: generated on first use or supplied by configuration, never in git or the database in clear; reveal and rotate need the admin password and are audited; retired keys stay readable. |
| FR-BKP-7 | History row per attempt with status, size, checksums, per-destination status, full error text, who and when; filters, search and paging. |
| FR-BKP-8 | Retention: newest N per frequency, never deletes manual or pre-restore backups, never the newest good backup, never anything involved in a restore. |
| FR-BKP-9 | Manual delete by the Owner only, typed confirmation, blocked while running or in a restore, audited. |
| FR-BKP-10 | Restore needs Owner role, a server switch off by default, and a typed phrase returned by a preview endpoint; verifies checksum and integrity, takes a pre-restore backup, restores, health-checks, rolls back to the safety backup on failure, and preserves history. |
| FR-BKP-11 | A test restore into a throwaway database every N days, then integrity check, then drop. |
| FR-BKP-12 | Documentation states which paths were tested on a dev machine and which need real infrastructure. |

## 12. Audit

- One EF interceptor writes an `AuditLog` row inside the same transaction as the change: who, role, when, action, entity, entity id, readable summary, changed fields (never secrets, never password hashes).
- Rows are hash chained (`SHA-256(prev | user | action | entity | details | createdAt)`), append-only through the API, and verifiable through an endpoint that walks the chain.
- A serialised writer for the chain (a database lock or a single writer queue) is used from the start; the Pharmacy's known weakness of shared parents under concurrency is not repeated.
- Owner-only retention setting, default 365 days, with "never delete"; a purge writes its own audit row.

## 13. Security model

- Sign-in by username or email, PBKDF2-SHA256 with 210,000 iterations, constant-time compare, one generic failure message, lockout 5 failures / 5 minutes.
- JWT access token 15 minutes with `sub`, role and permission claims; refresh token 48 random bytes stored as a hash, rotated on every use, reuse revokes the family; session list with revoke.
- Permissions are checked in the database on every request, not only from claims, so revoking takes effect immediately.
- Policies are declared per endpoint and mirrored by one role matrix document; a test calls every endpoint with every role and asserts allow or deny.
- Setup: first-run endpoint creates the first Owner, refuses once one exists, and needs a one-time setup token in production.
- Secrets: environment variables or protected storage only; `.env.example` in the repo, nothing else.
- Transport: HTTPS with a self-signed or local CA certificate on the LAN where the shop allows it; a documented plain-LAN mode with the risk written down.

### 13.1 Licensing layer: Super Admin above Owner

The owner decided on 2026-12-08 that he rents this system to the supermarket, so the platform account and the business account are different people (D-9).

- **Super Admin** is the vendor. It is created by the first-run setup, together with the installation id, and it is the only account that can create the Owner. It reads and writes the licence: seat count, permission ceiling, installation name. It has no business permission at all: no sale, no stock, no money, no customer. Its actions are audited and visible only to itself.
- **Owner** is the supermarket's owner. It creates staff, assigns roles and grants permissions, but only inside the ceiling the Super Admin allowed, and only up to the seat count.
- **Seats** count active users. Creating or reactivating beyond the count is refused with the limit and the escalation path named. Lowering the count never deletes anyone: it blocks new activations and lists the accounts that must be deactivated.
- **Permission ceiling** is a set of permission keys stored per installation. The Owner's grant screen shows only keys inside the ceiling; the API refuses any key outside it even if a hand-made request asks for it. Lowering the ceiling withdraws the excess grants immediately, and the affected users are told which permission they lost.
- **What withdrawal means, stated plainly:** losing a seat means the account can no longer sign in (its sessions are revoked on the next request) but its history stays; losing a permission means the next request that needs it is refused, with the screen showing why. Nothing is deleted, and no document, sale or journal entry is ever removed by a licensing change.
- **Fresh install:** the setup endpoint requires a setup token, creates the Super Admin only, and stops. The Super Admin then creates the Owner, sets the seat count and the ceiling, and the business can start. A second setup call is refused.
- **Enforcement:** the licence is checked in the request pipeline for every authenticated call (cheap, cached with a version stamp), and at the two places it can change (user activation, permission grant). The UI mirrors the same limits so a refusal is never a surprise, but the server is the control.
- Rate limits on authentication and on barcode resolve per terminal.

## 14. Deployment topology

| Environment | Where | Database | Purpose |
| --- | --- | --- | --- |
| Development | Developer machine | SQLite (tests), SQL Server LocalDB or Docker | Build and test |
| Demo (this phase) | MonsterASP, new site under the owner's account | SQL Server database on the host | Something the owner can open and click |
| Shop | On-premise Windows server, UPS, LAN | SQL Server Express on the same machine | Real operation |
| Optional remote | VPN into the shop, or a reverse proxy with mTLS | Same | Remote support and reporting |

The shop deployment ships as: an installer for the server (service, database creation, certificate, first-run), an installer for the POS client, and a documented restore procedure. Docker compose is provided for development and for Linux servers, not as the recommended shop install.

## 15. Observability

Serilog structured logs (no secrets, no bodies), a correlation id on every request and log line, `/health/live` and `/health/ready` (database, disk space, backup age), request timing, and a small operational page in the web app showing terminal heartbeats, database size, last backup and last restore test.

## 16. Testing strategy

| Layer | Tool | What it must cover |
| --- | --- | --- |
| Domain rules | xUnit | Pricing precedence pairs, unit conversion, tax rounding, FEFO, credit, return caps, transfer states |
| Application and API | xUnit + WebApplicationFactory on SQLite | Full sale, purchase receipt, transfer, credit sale, session close, adjustment, rollback on failure, duplicate idempotency, concurrent sales on one product |
| Concurrency | xUnit with two parallel transactions | No oversell under 8 parallel checkouts of the last unit |
| Desktop | xUnit on view models | Scanner buffering, cart arithmetic display, offline queue, receipt layout model |
| Web | Vitest + Playwright/puppeteer as in the Pharmacy | Navigation filter, guards, interceptors, validators, login/logout/refresh, role visibility, axe in light and dark |
| Load | k6 or the Pharmacy's node scripts | Barcode resolve and checkout targets from `SRS.md` 6.1, reported as measured numbers |
| Restore | Integration test | A backup restores to an empty database and row counts match |

## 17. Risks, with the plan for each

| Risk | Why it matters | Plan |
| --- | --- | --- |
| Offline multi-terminal stock conflicts | Silent stock and money loss | Reservation lease, reconciliation report, no automatic resolution (section 7) |
| Arabic thermal printing | Unreadable receipts on cheap printers | Two rendering paths plus a test page, verified on the owner's printer before Phase 8 closes |
| Weighing scale formats | Wrong price on weighed goods | Parser configured per format, validated against real labels; unverified formats cannot be enabled |
| WPF verification gap | UI cannot be checked here | Windows CI build and tests, plus owner-side screenshots and a hardware checklist |
| Scope size | 10 phases is months, not days | Phase order with usable milestones, and a live demo at the end of Phase 2 |
| SQL Server Express 10 GB cap | Long-term growth | Archive policy and monitoring from the start; alternative engine documented in `DATABASE_DESIGN.md` section 12 |

## 18. Corrections made in revision R1

| Contradiction | Resolution |
| --- | --- |
| Architecture rule 1 ("one pricing engine, no client computes a price") versus shadow mode computing prices offline | Rule 1 governs where price logic lives, not where it runs. The shadow terminal runs the **same** pricing engine compiled into the client, from the same rule set it downloaded, and the server recomputes every price on reconciliation; a difference is a defect, not a rounding allowance. The client never owns a second implementation, and the rule now says so explicitly. |
| Dashboard rollup refresh interval stated two ways | One number: the pre-aggregated day rows refresh every 15 minutes (section 10). The other figure is withdrawn; the dashboard shows the time of the last rollup rather than implying a faster one. |
| Per-terminal shadow reservations | One shared pool per warehouse, released on heartbeat expiry (section 7.2, corrected). Shadow mode is also phased after the shop has run online for a full cycle, so the first weeks are measured against real traffic. |
| SRS role table giving the Owner the Super Admin surfaces; first-run creating the Owner | The Owner never sees the licence, seats, ceiling or platform settings. The setup wizard creates the Super Admin only, and the Super Admin creates the Owner (FR-LIC-8). |
