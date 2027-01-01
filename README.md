# Enterprise Supermarket Management System

Windows Desktop POS + Angular management dashboard, running on one local server and one database inside the supermarket, with no internet dependency for selling.

One business, several warehouses, several cashier terminals. Not a multi-tenant product.

## Status

Phase 1 (discovery and analysis) is complete: the six design documents are in [`docs/`](docs).

| Document | What it holds |
| --- | --- |
| [SRS.md](docs/SRS.md) | Requirements by module, actors, glossary, screens, performance targets |
| [ARCHITECTURE.md](docs/ARCHITECTURE.md) | System shape, transactions, offline design, security, backup, testing |
| [DATABASE_DESIGN.md](docs/DATABASE_DESIGN.md) | 61 tables, relationships, indexes, immutability, growth |
| [API_SPECIFICATION.md](docs/API_SPECIFICATION.md) | Conventions, error shape, endpoint catalogue, key contracts |
| [BUSINESS_RULES.md](docs/BUSINESS_RULES.md) | Pricing precedence, tax, stock, returns, credit, postings, offline |
| [DEVELOPMENT_ROADMAP.md](docs/DEVELOPMENT_ROADMAP.md) | Ten phases with sizes, dependencies, decisions |

Phase 2 (foundation) is in progress: solution structure, identity, authorization and licensing, design system, shell, administration area, backup, audit, and the deployment to MonsterASP.

## Demo accounts

Development only. The API creates these three on startup when `ASPNETCORE_ENVIRONMENT=Development`;
a production installation seeds the roles and permissions and nothing else, and its first account is
made through the first-run setup screen.

| Account | Username | Password | Role | What it can do |
| --- | --- | --- | --- | --- |
| Platform admin | `superadmin` | `Passw0rd!` | SuperAdmin | Licence, tenants, the vendor screens |
| Shop owner | `owner` | `Passw0rd!` | Owner | The whole shop: catalogue, stock, purchasing, staff, settings |
| Cashier | `cashier` | `Passw0rd!` | Cashier | Point of sale and shifts only |

The interface is Arabic and right to left; the accounts are the same three whatever the language.

### The public demo entry

`/demo.html` on the deployed site signs a visitor in as a read-only account, so the demo never exposes an admin.
The page itself carries no credential: it calls `POST /api/v1/auth/demo-session`, and the account it signs in is
named in the deployment's configuration (`Demo:Session:Enabled`, `Demo:Session:Username`, `Demo:Session:Password`).
The route answers 404 unless the switch is on, so a deployment without a demo behaves as if it does not exist.

| Account | Username | Role | What it can do |
| --- | --- | --- | --- |
| Demo viewer | `demo.viewer` | Auditor | Read-only: audit trail, reports and every `.view` screen. No write permission |

Its password is a deployment secret: it lives in the host's configuration (`Demo:Session:Password`) and in the
owner's vault, never in this repository and never in the page.

## Demo trading

A development database also gets a week of trading, so the screenshots and the dashboard show a shop that looks lived
in rather than an empty one: goods arrive from a supplier, stock moves, and about ninety invoices are rung across the
week in cash, card and credit, with four customers buying on account. It runs on the development path only, behind
`Seed:DemoSales`, and it leaves a database that has already sold something alone.

## Screenshots

Every screen below is a real run of the dashboard against the seeded development database, in Arabic
and right to left, at 1440 wide.

| Sign in | Dashboard |
| --- | --- |
| ![sign in](docs/screenshots/01-sign-in.png) | ![dashboard](docs/screenshots/02-dashboard.png) |

| Point of sale | Products |
| --- | --- |
| ![pos](docs/screenshots/03-pos.png) | ![products](docs/screenshots/04-products.png) |

| The receipt the till prints | |
| --- | --- |
| ![receipt](docs/screenshots/20-pos-receipt.png) | |

| Categories | Suppliers |
| --- | --- |
| ![categories](docs/screenshots/05-categories.png) | ![suppliers](docs/screenshots/06-suppliers.png) |

| Customers | Stock balances and movement |
| --- | --- |
| ![customers](docs/screenshots/07-customers.png) | ![stock](docs/screenshots/08-stock.png) |

| Warehouse transfers | Warehouses |
| --- | --- |
| ![transfers](docs/screenshots/09-transfers.png) | ![warehouses](docs/screenshots/10-warehouses.png) |

| Cashier shifts | Purchasing |
| --- | --- |
| ![shifts](docs/screenshots/11-shifts.png) | ![purchasing](docs/screenshots/12-purchasing.png) |

| Reports | Users and permissions |
| --- | --- |
| ![reports](docs/screenshots/13-reports.png) | ![users](docs/screenshots/14-users.png) |

| Settings | My account |
| --- | --- |
| ![settings](docs/screenshots/15-settings.png) | ![account](docs/screenshots/16-account.png) |

**Mobile 390px and tablet 834px:**

| Dashboard on a phone | Point of sale on a phone | Dashboard on a tablet |
| --- | --- | --- |
| ![mobile dashboard](docs/screenshots/17-mobile-dashboard-390.png) | ![mobile pos](docs/screenshots/18-mobile-pos-390.png) | ![tablet dashboard](docs/screenshots/19-tablet-dashboard-834.png) |

## Stack

- Backend: ASP.NET Core (.NET 10 LTS), EF Core, SQL Server (SQLite for tests), Clean Architecture with four projects.
- Web: Angular 22, standalone components, signals, the same CSS token system and six palettes as the Pharmacy project.
- Desktop: WPF on .NET 10 (Phase 4).

## Conventions

Commit author is the repository owner. No secrets in the repository: `.env.example` only, and production settings stay out of git.
