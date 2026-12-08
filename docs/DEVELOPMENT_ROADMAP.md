# Development Roadmap

**Project:** Enterprise Supermarket Management System
**Phase:** 1 (plan). Phase 2 starts after this package is approved.

## 1. How the phases are sized

Sizes are in focused build days: a day means one working session of building, testing and reporting, not a calendar day with interruptions. They exclude the owner's review time and the time he needs to supply hardware, labels or answers.

The Pharmacy build showed the real ratio: the code takes about a third of the effort, verification takes the rest. Every phase below therefore carries its own verification work instead of assuming it happens later.

Honest total: **55 to 70 build days** to a production-ready system, spread over the ten phases. A claim that this lands in a week would be false, and the owner's own prompt forbids that claim.

## 2. Phase 2 in detail (the foundation, built first)

Phase 2 is the part the owner's Angular prompt already specifies precisely, so it does not wait for the business decisions. It is also what he will look at first, live on MonsterASP.

| Slice | Content | Exit criteria | Days |
| --- | --- | --- | --- |
| 2.1 Solution and versions | Four backend projects, contracts project, test projects, Angular app, `docs/VERSIONS.md` with verified versions and sources, `.env.example`, `.editorconfig`, CI workflow | Builds clean on a clean clone; architecture test passes; versions recorded | 2 |
| 2.2 Database and identity | EF Core, `SupermarketDb`, first migration (users, roles, permissions, audit, settings), SQLite for tests, PBKDF2 hashing, JWT and refresh rotation, lockout, setup endpoint with token | Integration tests: login, refresh, reuse detection, lockout, setup refuses a second Owner | 3 |
| 2.3 Authorization and licensing | Role matrix in one place, permission registry with Arabic labels, per-user grants, screen access, `[RequireAppPermission]`, audit interceptor with hash chain, plus the licensing layer: Super Admin above Owner, seats counted against active users, permission ceiling, withdrawal behaviour | Role matrix test calls every endpoint with every role; a grant outside the ceiling is refused by the API; the seat limit refuses the extra user; revoke takes effect on the next call; chain verifies | 4 |
| 2.4 Design system and shell | Tokens from the Pharmacy palette, six themes, light and dark, header, sidebar with icon rail, top navigation, breadcrumbs, navigation data file, i18n with Arabic keys, responsive rules, font-size control | Visual check at 360/768/1024/1440 in RTL and LTR, both modes, all themes; axe zero serious; no overlap | 4 |
| 2.5 Auth screens | Login, forgot, reset, setup, change password, profile, session list, sign-out everywhere | Real flow against a real database; screenshots in Arabic and English | 2 |
| 2.6 Administration area | Users, permissions, screen access, terminals (stub), backups, audit log, settings, branding | Each screen has loading, empty, error and denied states; permission labels Arabic only | 3 |
| 2.7 Backup and restore | Both modes, scheduler with one run per slot, encryption, key management, retention, guarded restore with safety backup and rollback, test restore | Schedule maths tests including DST; a restore into a throwaway database passes; key reveal needs the password | 4 |
| 2.8 Non-business plumbing | Error handling with problem JSON and codes, correlation id, structured logs, health endpoints, rate limits, security headers, OpenAPI, Postman collection | Every failure path returns a code; health endpoints answer; security headers present | 2 |
| 2.9 Deployment | MonsterASP site of its own, database, environment secrets, publish script, verification run | The app is live, migrated, and verified by opening it: load, theme switch, login, health | 2 |
| **Total** | | | **26** |

The demo at the end of Phase 2 is a real, empty shell: login, permissions, backup, audit, the design system, and no business modules. That is what the foundation prompt asks for and it is what the owner asked to see live.

## 3. Phases 3 to 10

### Phase 3. Products, units, barcodes, warehouses, stock (9 days)

Slices: catalog and categories, units and conversion, barcodes and internal generation, label printing model, warehouses, balances and ledger, batches and FEFO, transfers with the four states, counts and adjustments, catalog import and export.

Exit: the end-to-end scenario of the business prompt runs from a script against the API: create a product, attach a manufacturer barcode, receive 100 units, generate an internal barcode, print a label, scan it, check the balance and the movement ledger, run a transfer and a count, and verify that every quantity can be explained by movements.

### Phase 4. POS and selling (20 days)

Slices: pricing engine with the precedence tests, tax and rounding, the checkout transaction, sessions and cashboxes, payments and mixed payment, returns and cancellation, suspended sales, credit sales, the WPF client shell with scanner capture and keyboard shortcuts, receipt rendering with Arabic, offline journal.

Exit: a cashier sells retail and wholesale on a real terminal, prints a receipt in Arabic, returns two units, closes a session with a variance, and the dashboard, stock and journal agree with each other.

### Phase 5. Purchasing and finance (12 days)

Slices: suppliers, purchase orders, goods receipt with batches and landed cost, purchase invoices, purchase returns, supplier payments, the general ledger and posting service, expenses, customer payments and statements, financial reports.

Exit: the trial balance balances after a full day of mixed transactions; profit and loss matches the sales report's gross profit; a supplier statement reconciles to its ledger.

### Phase 6. Web management dashboard (7 days)

Slices: every business screen, dashboards per area, the global help panels, report shells, the operational status page.

Exit: an owner can run the business from the browser without touching the database, and every screen has its empty, loading and error states.

### Phase 7. Offline architecture (7 days)

Slices: terminal reservations, snapshot sync, shadow mode in the client, the outbox, the reconciliation handler and conflict screen, crash recovery.

Exit: with the server stopped, a terminal sells within its reservation; after restart, the queue drains, duplicates are rejected, a stock conflict produces a conflict row, and the balance matches a manual recount.

### Phase 8. Hardware and integrations (5 days plus the owner's hardware)

Slices: receipt printers, label printers, drawer, scale barcode formats, live scale, customer display, device test screens, the tax adapter skeleton.

Exit: each device prints or reads on the owner's real hardware, with a sample of each label and receipt kept in the repo as evidence. Anything not tested on real hardware is reported as untested, not as working.

### Phase 9. Reports and analytics (6 days)

Slices: the sales, inventory and finance report set, drill-down, exports, scheduled rollups, the slow and fast mover analysis.

Exit: each report reconciles to the source documents for a seeded month, totals match the dashboard, and every report drills through.

### Phase 10. Production readiness (6 days)

Slices: backup and restore drill, security review with findings, load tests with reported numbers, recovery tests, installers for the server and the POS, an update mechanism with rollback, user and administrator guides in Arabic, the tax adapter completed or explicitly deferred.

Exit: an install on a clean machine from the installer, a restore of a real backup, a load test at the target terminal count, and a written list of what remains unverified.

## 4. Milestones the owner can see

| Milestone | When | What he gets |
| --- | --- | --- |
| M1 Design package | Now | Six documents, the decision list, and the empty repo |
| M2 Live foundation | End of Phase 2 | A URL: login, permissions, backup, audit, the design system in Arabic |
| M3 Catalog and stock | End of Phase 3 | Products, barcodes, warehouses, transfers working in the browser |
| M4 Selling | End of Phase 4 | A real terminal selling and printing, sessions and returns |
| M5 Money | End of Phase 5 | Purchasing, ledger, profit that means something |
| M6 Full web | End of Phase 6 | The whole business manageable from the browser |
| M7 Offline | End of Phase 7 | Selling with the server down, and an honest reconciliation |
| M8 Shop ready | End of Phase 10 | Installers, load numbers, restore drill, guides |

## 5. Order, dependencies and what can run in parallel

- Phase 2 blocks everything and is the only phase that can start now.
- Phase 3 blocks Phase 4 (no products, no selling) and Phase 5 (no receipts without stock).
- Phase 4 and Phase 5 touch different modules and can overlap once Phase 3 is done, if the pricing engine and the ledger posting service are fixed first.
- Phase 6 follows Phases 4 and 5 for the screens, but its shell comes from Phase 2.
- Phase 7 needs Phase 4 and a terminal to test with. It is the riskiest phase and should not be squeezed.
- Phase 8 needs the owner's hardware. It can start with the parsers and the adapters, and cannot close without the devices.
- Phases 9 and 10 come last, but the reporting queries are written with the modules, not bolted on afterwards.

## 6. Decisions needed, grouped

### Before Phase 2 finishes

| Id | Question | Recommendation |
| --- | --- | --- |
| D-1 | ~~Database engine~~ **Answered 8 Dec 2026: SQL Server Express with a yearly archive** | Resolved; the archive job lands in Phase 5 |
| D-9 | ~~Owner and Super Admin: one account or two~~ **Answered 8 Dec 2026: two accounts.** Super Admin is the vendor, Owner is the supermarket, with seats and a permission ceiling | Resolved; Phase 2 slice 2.3 now includes the licensing layer (seats, ceiling, withdrawal behaviour) |

### Before Phase 4 (selling)

| Id | Question | Recommendation |
| --- | --- | --- |
| D-2 | VAT registration, rate, inclusive or exclusive pricing, e-receipt obligation | 14%, tax-inclusive, adapter deferred to Phase 10 |
| D-3 | Wholesale and credit in the first release | Yes for prices and tiers, credit sales with limits, statements |
| D-11 | Semi-wholesale definition | A price level of its own, resolved like wholesale |
| D-7 | Negative stock | Refused by default |
| D-12 | Refund method policy | Original method, cash only with approval |

### Before Phase 7 (offline)

| Id | Question | Recommendation |
| --- | --- | --- |
| D-6 | Is shadow mode allowed at all, and what reservation percentage | Off until he has used the system online for a month; then 15% |

### Before Phase 8 (hardware)

| Id | Question | Recommendation |
| --- | --- | --- |
| D-4 | Exact device models he owns or will buy | Send photos and one sample label per scale and label printer |
| D-5 | Receipt and label content | Start from a standard Egyptian retail receipt, then adjust |

### Before Phase 9 (reports)

| Id | Question | Recommendation |
| --- | --- | --- |
| D-8 | Fiscal year and business day start | Calendar year, midnight, both configurable |

### Also needed, but not blocking a phase

- D-10: how many terminals and warehouses now, and in two years.
- Whether employees need anything beyond accounts and permissions (the prompt has no payroll, unlike the Pharmacy).

## 7. What could make this plan wrong

| Risk | Effect | Mitigation |
| --- | --- | --- |
| The owner's answers arrive late | Phases 4, 7 and 8 stall | Phase 2 and 3 need none of them; the questions are asked now, once, in one list |
| Hardware differs from assumptions | Phase 8 rework | Adapters behind interfaces; nothing hard-coded to a model |
| Arabic printing on cheap printers | Receipts unreadable | Two rendering paths and a real print test before Phase 4 closes |
| Offline behaviour surprises the shop | Stock disputes | Shadow mode off by default, reservations when on, every conflict visible |
| Data volume past the Express cap | Growth stops in year two | Archive policy built in Phase 5, monitored from Phase 10 |
| Scope grows mid-build | Nothing finishes | The prompt's own rule: no placeholder marked complete, and a new request enters the roadmap instead of jumping the queue |

## 8. What is deliberately not promised

- A WPF client verified visually by this build process. It compiles and its view models are tested on Windows CI; the window itself is verified on the owner's machine.
- Hardware integration without the hardware.
- Tax Authority compliance before the adapter is built and accepted.
- A specific completion date. The phase order and sizes are honest; a calendar promise would not be.

## 9. Revision R1: what the review added, and the new phase totals

The independent review found seven blocking design defects. Each one lands in a phase, and the days below are the cost of doing it properly rather than later.

| Change | Phase | Days |
| --- | --- | --- |
| Scale barcode parsing built with selling (`ScaleBarcodeFormats`, prefix-first resolve, tolerance, tare) - the parser moves out of Phase 8; only the live scale hardware stays there | 4 | +4 |
| Oversight report, reason codes, per-role limits and approvals | 4 | +2 |
| No-receipt returns as a second path, with store credit | 4 | +1 |
| Counts on a live floor: snapshot, movement replay, counted-lines-only adjustment | 4 | +1 |
| Cash handling: rounding to a rounding account, blind count, X report, crashed-session recovery | 4 | +2 |
| Tax per product category plus the written inclusive formula | 4 | +1 |
| Arabic-normalized search column, index, and the same normalization in the terminal index | 3 | +1 |
| `SupplierProducts`, over-receipt tolerance, unexpected lines, receiving variance report | 5 | +2 |
| Shadow mode rebuilt on one shared pool per warehouse, phased after a full online cycle | 7 | +1 |
| E-receipt adapter with transmission state and batch upload after an outage | 9 | +1 |

New phase totals: Phase 3 **9** days, Phase 4 **20**, Phase 5 **12**, Phase 6 7, Phase 7 **7**, Phase 8 5, Phase 9 **6**, Phase 10 6. Phase 2 stays 26 days as built. Total delivery is now **98 working days** of build time, roughly 20 weeks at five days a week, before the owner's hardware lead time in Phase 8.
