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

## Stack

- Backend: ASP.NET Core (.NET 10 LTS), EF Core, SQL Server (SQLite for tests), Clean Architecture with four projects.
- Web: Angular 22, standalone components, signals, the same CSS token system and six palettes as the Pharmacy project.
- Desktop: WPF on .NET 10 (Phase 4).

## Conventions

Commit author is the repository owner. No secrets in the repository: `.env.example` only, and production settings stay out of git.
