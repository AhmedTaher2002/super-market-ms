# Enterprise Supermarket Management System

Windows Desktop POS + Angular management dashboard, running on one local server and one database inside the supermarket.

Offline note (mini offline, not full PWA): the POS caches scanned products locally, and cash sales made while offline are queued in the browser and synced in order when the connection returns (no duplicates — only synced sales leave the queue). Card and credit sales need a connection. Other screens need the API.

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

## Stack

- Backend: ASP.NET Core (.NET 10 LTS), EF Core, SQL Server (SQLite for tests), Clean Architecture with four projects.
- Web: Angular 22, standalone components, signals, the same CSS token system and six palettes as the Pharmacy project.
- Desktop: WPF on .NET 10 (Phase 4).

## Conventions

Commit author is the repository owner. No secrets in the repository: `.env.example` only, and production settings stay out of git.
