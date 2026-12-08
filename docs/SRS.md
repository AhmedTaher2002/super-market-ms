# Software Requirements Specification

**Project:** Enterprise Supermarket Management System (Windows Desktop POS + Angular Management Dashboard)
**Repository:** https://github.com/AhmedTaher2002/super-market-ms (empty at the time of writing: created 2026-12-08 03:02 EET, no commits, no branches)
**Phase:** 1 (analysis only, no implementation code)
**Owner:** Ahmed Taher
**Date:** 2026-12-08

## 0. Where this document comes from

Two specifications written by the owner on WhatsApp on 2026-12-08 are the source of truth for this document:

1. The business master prompt (`wamid.HBgMMjAxMDk2MzE4MTI1FQIAEhgWM0VCMDIyQTU1MDg4MUI5NzIwNEUxNgA=`), sections 1 to 33.
2. The Angular foundation prompt (`wamid.HBgMMjAxMDk2MzE4MTI1FQIAEhgUM0FBOTQ5NjUwRTY5QkYwNjY0NzUA`), sections 0 to 9, which owns the design system, shell, authentication, admin area, backup, audit and permissions.

Three placeholders in the foundation prompt were filled by the owner on 2026-12-08 03:00 EET: `MULTI_COMPANY` = no, `STACK_OVERRIDE` = the Angular conventions of the Pharmacy repo (`AhmedTaher2002/Enterprise-Pharmacy-MS`), `PROJECT_ROLES` = the nine roles in section 2 below.

The repository is empty. Everything here is designed from those prompts plus the conventions read out of the Pharmacy repo. Where a requirement in the prompts cannot be met as written, this document says so in section 13 instead of quietly promising it.

## 1. Scope

### 1.1 In scope

One supermarket business operating on its own local network, with:

- a Windows desktop POS used by cashiers on several terminals;
- an Angular web dashboard used by the owner, managers, accountants, warehouse staff and administrators;
- a local application server and one relational database on the shop's LAN;
- full operation without internet access;
- retail and wholesale selling, multiple warehouses, product units and conversions, manufacturer and internal barcodes, label printing, weighing scales, purchasing, suppliers, customers with credit, cashier sessions and cashboxes, financial records, reports, audit, permissions, backup and restore;
- Arabic-first UI with English available.

### 1.2 Out of scope for the first release

- Multi-tenant or multi-company operation. One business, no tenant column anywhere (owner decision, 2026-12-08).
- Payroll and salaries. The prompt lists employees and permissions, not payroll. HR here means user accounts, roles, and who did what.
- E-commerce, delivery, loyalty points, gift cards, manufacturing or recipe costing, fixed-asset accounting, multi-currency.
- A public cloud service. Remote access is an optional, secured extension, not a requirement.
- Mobile applications. The web dashboard is responsive; a phone app is not part of this release.
- Direct filing of VAT returns. The tax adapter submits e-receipts and e-invoices; it does not file declarations.

### 1.3 What "done" means for the whole project

The owner's own definition (business prompt, section 32) is adopted without change: a module is complete only when the database design, backend logic, validation, permission enforcement, frontend wiring, loading and error states, business rules, audit logging, unit tests and passing integration tests all exist, and documentation is updated. A screen that exists without those is reported as not done.

## 2. Actors and roles

Roles are fixed by the owner. A user holds exactly one role. Fine-grained permissions can be granted per user on top of the role (section 15).

| Role | Main job | Typical access |
| --- | --- | --- |
| Owner | Owns the business inside the installation | Every business screen and every report, capped by the permission ceiling the Super Admin sets. Never the Super Admin surfaces (licence, seat count, ceiling, platform settings): those belong to the vendor account above it |
| Administrator | Runs the system day to day | Users, permissions, settings, backup, audit, all business screens |
| General Manager | Watches the business | All reports, approvals, no user administration |
| Accountant | Money | Finance, customer and supplier balances, expenses, reports; no stock edits |
| Warehouse Manager | Stock | Products, warehouses, transfers, counts, receiving; approve adjustments |
| Warehouse Employee | Moves goods | Receive, transfer, count; no pricing or approvals |
| Cashier | Sells | POS, own sessions, own returns within limits |
| Purchasing Employee | Buys | Suppliers, purchase orders, goods receipt; no payments |
| Auditor | Checks | Read-only across modules plus the audit log |

### 2.1 Two levels of account

The nine roles above belong to the supermarket. Above them sits one platform account, decided by the owner on 2026-12-08 (D-9), because he rents this system to the supermarket:

| Level | Account | Who holds it | What it does |
| --- | --- | --- | --- |
| Platform | Super Admin | The vendor, Ahmed himself | Creates the Owner account, sets the seat count, decides which permissions the Owner may grant, reads platform settings and the licence state. Never sells, never touches stock, money or a customer |
| Business | Owner, then the eight roles below it | The supermarket | Runs the business, inside the ceiling the Super Admin set |

Fresh install: the setup wizard creates the Super Admin and nothing else, because the vendor installs the system. The Owner account is then created by the Super Admin (FR-LIC-8), and only after that can any business account exist. No business role, including the Owner, can be created before the Super Admin exists.

The Super Admin is not a business role. It never appears on an invoice, a report or an approval, and the Owner cannot see, edit, disable or demote it. There is still one business per installation and no tenant column anywhere: the licensing layer adds seats and a permission ceiling, nothing else (FR-LIC-1 to FR-LIC-7).

## 3. Glossary

| Term | Meaning here |
| --- | --- |
| Warehouse (مخزن) | A physical stock location. Types: main store, sales floor, cold storage, reserve. Each holds its own balance. |
| Terminal (كاشيرة / نقطة بيع) | One Windows POS installation with its own id, its own cashbox and its own invoice number range. |
| Base unit (وحدة أساسية) | The unit stock is counted in, per product. All balances are stored in it. |
| Selling unit (وحدة بيع) | Piece, box, carton, dozen, kilogram, and so on, with a conversion factor to the base unit. |
| Batch (تشغيلة) | A received lot with a batch number and expiry, used when the product tracks expiry. |
| Stock movement (حركة مخزون) | One immutable signed line in the stock ledger. Every balance change produces one. |
| Idempotency key | A client-generated key on a write request, so a retry can never post twice. |
| Cashier session (وردية) | One cashier, one terminal, one cashbox, from open to close. |
| Suspended sale (فاتورة معلقة) | A parked cart that is not yet a sale. |
| Shadow mode | A terminal selling while the local server is unreachable, from its own local database. |
| Reconciliation | The controlled merge of shadow-mode sales back into the central database. |

## 4. Business context and the operating model

One business. Several warehouses, including the sales floor. Several POS terminals on the shop LAN. One local server running the API and the database. Cashiers scan and sell; the web dashboard is used for everything else. Internet is not needed for any sale.

Three failure modes must be distinguished, because they need different designs:

1. **Internet down, local server up** (the common case). Nothing changes. Sales, printing, dashboards all continue on the LAN. Only remote access, cloud backup and e-receipt submission are affected, and those queue.
2. **Local server down or unreachable from a terminal** (power loss, restart, switch failure). A terminal either stops selling or enters shadow mode, per the owner's policy (decision D-6). Shadow mode is specified in `ARCHITECTURE.md` section 8.
3. **Terminal down**. Sales continue on the other terminals. A session that was open is recovered or force-closed by a manager with an audit entry.

## 5. Functional requirements

Each requirement has an id, a testable statement, and a phase (see `DEVELOPMENT_ROADMAP.md`). "A" requirements are needed for the first usable release.

### 5.1 Dashboard (FR-DASH)

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-DASH-1 | The dashboard shows today's sales split into retail and wholesale, transaction count, gross profit, purchase value, inventory value, low-stock count, expiring and expired counts, supplier and customer balances, cashbox balances, and recent transactions and stock movements. | 6 |
| FR-DASH-2 | Every figure is computed from persisted invoices, movements and payments at request time (or from a materialised rollup refreshed on write). No figure may be a constant, a random value or an estimate. | 6 |
| FR-DASH-3 | Figures are filtered by date range, warehouse, cashier, category, sales type and payment method, and the filter is part of the URL so a view can be bookmarked. | 6 |
| FR-DASH-4 | Net profit appears only when the general ledger is live (section 5.13) and is labelled as after expenses; until then the card is absent, not zero. | 6 |
| FR-DASH-5 | A figure that cannot be computed (for example profit with a missing cost) shows the reason, not a blank or a zero. | 6 |

### 5.2 Point of sale (FR-POS)

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-POS-1 | A scanned barcode goes from scanner input to a priced cart line without mouse use: scanner keystrokes are captured at all times, including while a modal is closed and after a dialog. | 4 |
| FR-POS-2 | The cart shows product name, unit, unit price, quantity, line discount, line total, and the invoice shows subtotal, discount, tax, total, paid, remaining and change. | 4 |
| FR-POS-3 | Sales types: retail, semi-wholesale, wholesale, customer-specific price list. The cashier can pick the type, or the system resolves it from the customer and quantity when configured to. | 4 |
| FR-POS-4 | Payment methods: cash, bank card, wallet, bank transfer, customer credit, and a mix of them on one invoice. The sum of payments plus credit must equal the total, or the sale is refused with a clear message. | 4 |
| FR-POS-5 | Suspend and resume a sale; edit quantity; remove a line; reprint a receipt. | 4 |
| FR-POS-6 | Price override and discount above the cashier's limit require a permission, are logged with the original price and the user, and never change an issued invoice. | 4 |
| FR-POS-7 | Full and partial returns, always against the original invoice, capped at sold minus already returned, at the original price and tax treatment. | 4 |
| FR-POS-8 | Invoice cancellation requires a permission and writes a reversal, never a delete. | 4 |
| FR-POS-9 | The POS keeps a local product and price index so typing in the search box does not call the API per keystroke, and a scan resolves in under 100 ms p95 on the terminal. | 4 |
| FR-POS-10 | The POS shows the available quantity in the selling warehouse for the scanned product and refuses a sale that would make stock negative unless the owner allows negative stock (decision D-7). | 4 |
| FR-POS-11 | Keyboard shortcuts for every frequent action, documented on a help overlay (F-keys and a printable card). | 4 |
| FR-POS-12 | Cash drawer opens on a cash payment; the customer display shows the running total. | 8 |

### 5.3 Products (FR-PROD)

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-PROD-1 | Product record: Arabic name, English name, SKU, description, category, brand, manufacturer, image, tax category, base unit, purchase unit, selling units, cost, retail price, wholesale price, minimum and maximum stock, reorder level, batch tracking flag, expiry tracking flag, active flag. | 3 |
| FR-PROD-2 | Categories are hierarchical to any depth, user-created, and never deleted while products reference them (archive instead). | 3 |
| FR-PROD-3 | Variants (size, weight, flavour, pack, colour) are modelled as variants of one product, not as separate duplicate products. | 3 |
| FR-PROD-4 | A product's stock, cost and prices are visible per warehouse. | 3 |
| FR-PROD-5 | Import and export of the catalog through a CSV/XLSX template with a dry-run preview and a row-level error report. | 3 |

### 5.4 Units and conversion (FR-UNIT)

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-UNIT-1 | Each product has one base unit and any number of selling units, each with a conversion factor to the base unit. | 3 |
| FR-UNIT-2 | Stock is stored only in base units as a decimal; conversion happens at the edges (scan, purchase, transfer, count). | 3 |
| FR-UNIT-3 | A unit can carry its own barcode, purchase price, retail price, wholesale price, minimum quantity and quantity price tiers. | 3 |
| FR-UNIT-4 | Fractional quantities are supported for weighed goods; every quantity is decimal, never floating point. | 3 |
| FR-UNIT-5 | A conversion that would produce a negative or invalid quantity is refused with the reason. | 3 |

### 5.5 Barcodes (FR-BAR)

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-BAR-1 | Supported types: EAN-13, EAN-8, UPC-A, Code 128, Code 39, QR, and configurable internal formats. | 3 |
| FR-BAR-2 | A scan resolves barcode to product and selling unit, and then to the current price for that unit. | 3 |
| FR-BAR-3 | One product can hold several barcodes, each bound to a unit (piece, carton, and internal ones). | 3 |
| FR-BAR-4 | Internal barcodes are generated under a configured prefix and a sequence, are unique, and can be printed on labels and reprinted. | 3 |
| FR-BAR-5 | The barcode is never the primary key of a product. ProductId, SKU and barcode are separate. | 3 |
| FR-BAR-6 | Label printing: pick products and units, quantity of labels, size and template, preview, print, reprint a previous job, save templates. | 3 |
| FR-BAR-7 | Printer adapters are explicit: ESC/POS for receipt printers, ZPL and TSPL for label printers, plus a Windows driver fallback. No assumption that all printers share a command language. | 8 |

### 5.6 Weighing scales (FR-SCALE)

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-SCALE-1 | Weighed goods sell in kilograms or grams with decimal quantities. | 3 |
| FR-SCALE-2 | A configurable parser reads scale-printed barcodes: prefix, product code length, weight digits, price digits, check digit, format. Several formats can be configured and tried in order. | 8 |
| FR-SCALE-3 | A live scale connected to the terminal can send weight to the POS line. | 8 |
| FR-SCALE-4 | Each configured format is validated against a real sample label before it is enabled. Until samples exist the parser is configured but marked unverified. | 8 |

### 5.7 Pricing (FR-PRICE)

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-PRICE-1 | One pricing engine resolves a line price. No controller, page or client computes a price of its own. | 4 |
| FR-PRICE-2 | Price levels: retail, semi-wholesale, wholesale, customer-specific price list, promotion, and quantity tiers. | 4 |
| FR-PRICE-3 | Precedence is documented and tested (see `BUSINESS_RULES.md` BR-P-1 to BR-P-9). | 4 |
| FR-PRICE-4 | An override keeps the original price on the line, is attributed to a user, and appears in the audit log. | 4 |
| FR-PRICE-5 | Changing a price never changes an issued invoice or a completed return. | 4 |
| FR-PRICE-6 | Profit uses the actual cost of the units sold, not the current price list. | 4 |

### 5.8 Warehouses and transfers (FR-WH)

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-WH-1 | Warehouse record: code, name, type, address, responsible employee, active flag. | 3 |
| FR-WH-2 | Transfer workflow: draft, approved, shipped, received. Invalid transitions are refused. | 3 |
| FR-WH-3 | Shipped quantity moves to an in-transit account; received quantity increases the destination; total business stock changes only on receipt of a discrepancy, and that difference is recorded. | 3 |
| FR-WH-4 | Partial receipts and discrepancies (short, damaged, over) are supported, each with a reason. | 3 |
| FR-WH-5 | A transfer records requested by, approved by, shipped by, received by and the times. The approver cannot be the requester. | 3 |
| FR-WH-6 | A terminal sells from exactly one warehouse, set on the terminal record. | 4 |

### 5.9 Inventory (FR-INV)

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-INV-1 | Every quantity change writes an immutable stock movement with type, warehouse, product, unit, quantity in base units, batch, reference document, user and time. | 3 |
| FR-INV-2 | Movement types: purchase receipt, sales issue, sales return, purchase return, transfer out, transfer in, adjustment, damage, expiry write-off, opening balance, count correction. | 3 |
| FR-INV-3 | Balances are per warehouse and product, in base units, guarded so concurrent sales cannot oversell (conditional update, conflict returns 409). | 3 |
| FR-INV-4 | Batch and expiry tracking per product, with FEFO allocation; an override needs a reason and a permission. | 3 |
| FR-INV-5 | Expired stock cannot be sold. | 3 |
| FR-INV-6 | Physical count: count sheet, variance, approval, adjustment movement, and a refusal if the stock changed while counting. | 3 |
| FR-INV-7 | Valuation is moving weighted average per warehouse, reported with the method named on the report. | 5 |
| FR-INV-8 | Alerts: below minimum, reorder suggestion, slow and fast movers, ageing. | 9 |

### 5.10 Purchasing and suppliers (FR-PUR)

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-PUR-1 | Supplier record with balances, payment terms and price history. | 5 |
| FR-PUR-2 | Purchase order, goods receipt, purchase invoice, payment. Stock increases at goods receipt only, once. | 5 |
| FR-PUR-3 | Partial deliveries, multiple warehouses, several units per line, batch numbers, expiry, discounts, taxes and additional landed costs (freight, duty) distributed to lines. | 5 |
| FR-PUR-4 | A duplicate receipt post is refused by idempotency, not by operator care. | 5 |
| FR-PUR-5 | Purchase returns against a receipt or invoice, with stock and supplier balance effects. | 5 |
| FR-PUR-6 | Supplier price comparison across the last N purchases. | 5 |

### 5.11 Customers and credit (FR-CUST)

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-CUST-1 | Customer record: name, phone, address, type (retail, wholesale, semi-wholesale, VIP, credit), price list, credit limit, opening balance, current balance. | 4 |
| FR-CUST-2 | Registration stays optional for a retail sale; a walk-in sale needs no customer. | 4 |
| FR-CUST-3 | Credit sales are refused above the limit unless a permission holder approves, and the approval is logged. | 4 |
| FR-CUST-4 | Customer receipts, partial payments, returns and a statement of account derived from transactions, never from an edited balance field. | 5 |

### 5.12 Cashier sessions and cashboxes (FR-CASH)

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-CASH-1 | A session records cashier, terminal, cashbox, opening cash, opening time, closing time, expected cash, counted cash, variance. | 4 |
| FR-CASH-2 | One open session per terminal; a second one is refused unless explicitly configured otherwise. | 4 |
| FR-CASH-3 | Cash movements in a session: sale, refund, expense, withdrawal, deposit, each with type, amount, method, source, reference, user and time. | 4 |
| FR-CASH-4 | Expected cash is computed from movements, never typed; the variance is stored and reported. | 4 |
| FR-CASH-5 | Closing a session with a variance needs a reason and a permission, and is audited. | 4 |

### 5.13 Finance and accounting (FR-FIN)

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-FIN-1 | The system posts every financial event to a general ledger as balanced journal lines: sale, sale return, purchase, purchase return, customer payment, supplier payment, expense, cash transfer, opening balance, stock adjustment value. | 5 |
| FR-FIN-2 | Revenue, cash collected, receivables and payables are separate figures and never substituted for each other. | 5 |
| FR-FIN-3 | Reversals are reversal entries, never edits or deletes. | 5 |
| FR-FIN-4 | Reports: trial balance, profit and loss, cash flow, receivables, payables, cashbox statements, COGS. | 5 |
| FR-FIN-5 | The chart of accounts is fixed and documented; the release adds accounts only through a migration, not through a free-form UI. | 5 |

### 5.14 Returns (FR-RET)

Covered by FR-POS-7 and FR-PUR-5, with these extra rules: a return references its original document; refund uses the original payment method where that method is still available, otherwise cash with a permission; returned goods do not re-enter sellable stock when marked damaged, expired or needing inspection.

### 5.15 Users, roles and permissions (FR-RBAC)

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-RBAC-1 | Nine roles (section 2), one per user, mirrored in one constants file on the backend and one on the frontend. | 2 |
| FR-RBAC-2 | A permission registry with a stable key and an Arabic label per permission (for example `sales.price-override`, `sales.discount-approve`, `stock.adjust`, `finance.view-profit`). | 2 |
| FR-RBAC-3 | Permissions can be granted per user on top of the role, take effect on the next request without a re-login, and every change is audited with before and after. | 2 |
| FR-RBAC-4 | Every endpoint that mutates or reveals money, stock or personal data declares its policy; a test calls each endpoint with each role and asserts allow or deny. | 2 |
| FR-RBAC-5 | Screen visibility can be restricted per user or role, and the API enforces the same restriction, not only the menu. | 2 |
| FR-RBAC-6 | Every permission surface (custom role screen, user permissions, screen access) shows Arabic labels only, grouped by area, with the English key as a tooltip at most. This is a known defect in the Pharmacy build and must not repeat here. | 2 |

### 5.15a Licensing (FR-LIC)

**FR-LIC-8 (added in R1):** the Owner account is created by the Super Admin, and no business account of any kind can exist before it. This settles the first-run question: the setup wizard creates the Super Admin only.

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-LIC-1 | One Super Admin account exists per installation, created by the first-run setup, and it is the only account that can create, disable or replace the Owner. | 2 |
| FR-LIC-2 | A seat count is stored on the installation and counts active users. Creating or reactivating a user beyond the count is refused with a clear message naming the limit and who to ask, and the refusal is audited. | 2 |
| FR-LIC-3 | A permission ceiling is stored per installation: the set of permission keys the Owner may grant. The Owner can grant any subset of it, to any role or user, and nothing outside it. | 2 |
| FR-LIC-4 | The Super Admin can change the seat count and the ceiling at any time. Lowering the ceiling withdraws the excess grants on the next request, and the affected users see which permission they lost and why. | 2 |
| FR-LIC-5 | Lowering the seat count below the number of active users never deletes a user. It blocks new activations and lists which accounts must be deactivated to get under the limit. | 2 |
| FR-LIC-6 | The Owner cannot read, change or infer the licence beyond its own limits, cannot modify the Super Admin account, and cannot grant a permission outside the ceiling, even by editing a request by hand. | 2 |
| FR-LIC-7 | Every licensing change is audited with before and after, and the Super Admin's own actions are visible in the audit log to the Super Admin only. | 2 |

### 5.16 Reports (FR-REP)

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-REP-1 | Sales reports: daily, monthly, annual, wholesale versus retail, by cashier, product, category, payment method, hour and weekday, returns and cancellations. | 9 |
| FR-REP-2 | Inventory reports: balances, valuation, warehouse comparison, movements, expiring, expired, damaged, slow and fast movers, adjustments. | 9 |
| FR-REP-3 | Financial reports: gross profit, net profit, COGS, cashbox statements, customer and supplier balances, expenses, receivables, payables. | 9 |
| FR-REP-4 | Every report filters by date, warehouse, product, customer, and pages on the server; totals are computed on the full filtered set, not the page. | 9 |
| FR-REP-5 | Every report drills down to the source documents. | 9 |
| FR-REP-6 | Export to Excel and PDF, and a print layout that fits A4 in Arabic. | 9 |

### 5.17 Desktop POS application (FR-DESK)

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-DESK-1 | A genuine Windows desktop application (WPF on .NET 10) with full-screen POS mode, large touch targets, keyboard-first operation, Arabic RTL and English. | 4 |
| FR-DESK-2 | The desktop client uses the same API and the same business rules as the web app; it never re-implements pricing, tax, stock or credit rules. | 4 |
| FR-DESK-3 | Device integration through interfaces (scanner, receipt printer, label printer, drawer, scale, customer display), with configuration and test screens per device. | 8 |
| FR-DESK-4 | Receipts print on 58 mm and 80 mm, with template, business header, invoice number, date, cashier, lines, discounts, tax, payment breakdown, total, change, return policy, and correct Arabic. | 4 |
| FR-DESK-5 | The client updates itself from the local server, with a version check at start and a rollback to the previous version if the new one fails to start. | 10 |
| FR-DESK-6 | The client keeps working through a LAN drop in shadow mode (section 5.19). | 7 |

### 5.18 Web dashboard (FR-WEB)

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-WEB-1 | The Angular app provides all management screens, grouped as: Dashboard, Sales, Products, Barcodes, Warehouses, Inventory, Purchasing, Suppliers, Customers, Cashboxes, Finance, Employees, Reports, Administration. | 6 |
| FR-WEB-2 | The shell, navigation, design tokens, themes, light and dark modes, login screens, admin area, backup, audit and permissions follow the foundation prompt and the Pharmacy conventions (see `ARCHITECTURE.md` section 9). | 2 |
| FR-WEB-3 | Responsive from 360 px to 1440 px, RTL and LTR, light and dark, every color theme, with no overlap and no sideways scroll. | 2 |
| FR-WEB-4 | Every module has a contextual help panel: what it does, why, how to use it, the business rules, related modules, common mistakes. | 6 |
| FR-WEB-5 | Every list has loading, empty, error and access-denied states, and server-side paging, sorting, filtering and search. | 2 |

### 5.19 Offline operation (FR-OFF)

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-OFF-1 | An internet outage changes nothing for selling, printing, dashboards or reports on the LAN. | 4 |
| FR-OFF-2 | When the local server is unreachable, a terminal enters shadow mode only if the owner enables it, using a local SQLite database with a product, price and stock snapshot leased from the server. | 7 |
| FR-OFF-3 | Shadow sales carry the terminal's own invoice range and their own idempotency keys, so no two terminals can produce the same invoice number. | 7 |
| FR-OFF-4 | Stock sold in shadow mode is drawn from a reservation the terminal holds; if the reservation is exhausted the terminal stops selling that product rather than overselling silently. | 7 |
| FR-OFF-5 | On reconnect, queued sales post oldest first, duplicates are rejected by idempotency, and every difference is written to a reconciliation report a manager must review. | 7 |
| FR-OFF-6 | A terminal that reconnects after a long absence shows its unreconciled count and refuses to leave shadow mode until the queue drains. | 7 |
| FR-OFF-7 | Recovery after a crash or power loss: the cart is restored from the local journal, or explicitly discarded with a log line. | 7 |

### 5.20 Backup and disaster recovery (FR-BKP)

Follows the foundation prompt section 3 without reduction: two modes (engine-native and logical), scheduling with one run per slot, destinations (local folder, optional cloud), AES-256-GCM encryption with key management, retention rules, guarded restore with a safety backup and rollback, test restores, and an audit trail of its own. Requirements are numbered FR-BKP-1 to FR-BKP-12 in `ARCHITECTURE.md` section 11 and are not duplicated here.

### 5.21 Security (FR-SEC)

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-SEC-1 | Passwords hashed with PBKDF2-SHA256 (210,000 iterations, 16-byte salt), never stored or logged in clear. | 2 |
| FR-SEC-2 | Short-lived access token, rotating refresh token stored only as a hash, session list and revoke. | 2 |
| FR-SEC-3 | Lockout after 5 failed sign-ins for 5 minutes, and the same generic message for every failure. | 2 |
| FR-SEC-4 | Authorization on the server for every critical action; the client is never trusted. | 2 |
| FR-SEC-5 | All SQL parameterised; no string-built queries. | 2 |
| FR-SEC-6 | Security headers, rate limiting on authentication, CORS from configuration, secrets only from environment or protected storage. | 2 |
| FR-SEC-7 | Tamper-evident audit log (hash chained), append-only through the API, with retention controlled by the Owner. | 2 |
| FR-SEC-8 | Local network traffic over HTTPS where the deployment allows it, and a documented plain-LAN mode with its risk stated. | 10 |

### 5.22 Egyptian market (FR-EG)

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-EG-1 | Currency EGP with two decimals, Arabic and English, Arabic numerals and dates where configured. | 2 |
| FR-EG-2 | Tax is configuration, per tax category and per product, defaulting to the rate the owner sets (14% VAT is the current default). | 4 |
| FR-EG-3 | An e-receipt and e-invoice adapter isolated behind an interface, with submission status, accepted and rejected responses, retry, and reconciliation. | 10 |
| FR-EG-4 | No claim of official compliance anywhere until the adapter is implemented and accepted by the Tax Authority. The documents and the UI say "not connected" until then. | 10 |
| FR-EG-5 | An offline queue for submissions, because the Tax Authority needs internet and the shop may not have it at the moment of sale. | 10 |


### 5.23 Weighed goods (FR-SCALE, revised)

Added in revision R1 after independent review; supersedes the Phase column of section 5.6.

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-SCALE-5 | A scale label is never stored as a product barcode. It carries a different number per pack, so it cannot sit in a unique barcode column. The scale prefix is a routing key, not a product identifier. | 4 |
| FR-SCALE-6 | `ScaleBarcodeFormats` holds, per store: prefix, PLU length, weight digits, price digits, weight divisor (grams or kilograms), embedded check-digit rule, and an enabled flag. Several formats coexist because scale brands differ, and a store may run two brands. | 4 |
| FR-SCALE-7 | Resolve branches on prefix **before** the unique barcode lookup: a label whose prefix matches an enabled format returns `kind=scale` with `plu`, `productId`, `weightGrams`, `labelPrice` and the matched format id. A label whose prefix matches nothing falls through to the ordinary barcode path. | 4 |
| FR-SCALE-8 | The scale parser (FR-SCALE-2) is built in Phase 4, with the selling flow, not in Phase 8. Phase 8 keeps only the live scale hardware and the sample-label validation against real labels (FR-SCALE-4). | 4 |
| FR-SCALE-9 | A scale line prices as quantity (weight) times unit price. The label price is compared with the computed price; a difference beyond the configured tolerance (absolute amount or percentage, set per store) raises a supervisor prompt with a reason code, or is accepted silently inside tolerance. The decision is recorded on the line. | 4 |
| FR-SCALE-10 | Tare weight is a product attribute (packaging weight) and is subtracted from the weighed quantity before pricing. A line records gross weight, tare and net weight. | 4 |
| FR-SCALE-11 | A scale label with an unknown PLU, or a PLU that maps to a product that is not sold by weight, is refused with a clear message. It never falls back to a guessed product. | 4 |

### 5.24 Returns, second path (FR-RET, revised)

Supersedes the paragraph of section 5.14 and extends FR-POS-7.

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-RET-1 | Path A, with receipt: the return references its original invoice line, refunds the price actually paid, and reverses the exact tax and cost of that line. | 4 |
| FR-RET-2 | Path B, without receipt, is a first-class path, because it is the common case in a supermarket. The cashier scans the item; the price is the current retail, or the lowest price the item sold at within a configured window, whichever the store policy says. | 4 |
| FR-RET-3 | A no-receipt refund requires a permission, a reason code, and either store credit or cash inside a per-role cash limit. Above the limit it needs a supervisor. Every such refund writes an oversight entry (FR-OVS-1). | 4 |
| FR-RET-4 | A no-receipt refund never exceeds the quantity that could plausibly have been sold: the system warns when the day's sold quantity for that product is below the refunded quantity. | 4 |
| FR-RET-5 | Store credit is issued as a customer credit or a credit note with its own document number and expiry, and is redeemable at the POS. | 4 |

### 5.25 Oversight and reason codes (FR-OVS)

New in revision R1.

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-OVS-1 | An Oversight report per cashier per day: post-sale voids, refunds with no invoice, manual price overrides, discounts, no-sale drawer opens, and sessions closed with a variance. Ranked by value, each row drilling through to the source document. | 4 |
| FR-OVS-2 | Reason codes are mandatory, chosen from a managed list, on: a manual price override, a discount above the role's limit, a no-receipt refund, and a no-sale drawer open. A reason code carries a code, an Arabic label, an active flag and the areas it may be used in. | 4 |
| FR-OVS-3 | Limits are per role, not global: maximum override percentage, maximum discount percentage and amount, maximum no-receipt cash refund, maximum no-sale opens per shift. Exceeding a limit routes to a supervisor approval, which is itself audited. | 4 |
| FR-OVS-4 | Every oversight row is immutable once written and is included in the audit chain. Nobody, including the Owner, can delete an oversight row through the API. | 4 |

### 5.26 Physical counts on a live floor (FR-INV, revised)

Supersedes the count rules of section 5.9.

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-INV-C1 | A count takes a stock snapshot at the moment it starts. Counting then proceeds while the shop keeps selling and receiving. | 4 |
| FR-INV-C2 | Movements after the snapshot are replayed against the counted quantity, so the variance is counted quantity minus (snapshot plus movements after snapshot). Counting a live floor never requires closing it. | 4 |
| FR-INV-C3 | Only counted lines adjust stock. An uncounted line is left untouched and reported as not counted; it never adjusts to zero. | 4 |
| FR-INV-C4 | Freezing the warehouse is optional and reserved for a full count, chosen at start, and it is a flag on the session, not a requirement. | 4 |

### 5.27 Receiving what the supplier delivered (FR-PUR, revised)

Supersedes the receiving rules of section 5.10.

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-PUR-R1 | `SupplierProducts` maps supplier, the supplier's own item code, product and pack size. Without it every invoice line is a manual lookup and the case barcode on the carton cannot be scanned. | 5 |
| FR-PUR-R2 | Over-receipt tolerance is set per supplier (percentage or absolute quantity). Inside tolerance the receipt posts; above it, a permission and a reason code are required. | 5 |
| FR-PUR-R3 | Unexpected lines are allowed with a permission and a reason code: a product the order never had is received and flagged, never silently refused. | 5 |
| FR-PUR-R4 | A receiving variance report shows, per receipt, ordered versus received versus accepted, the tolerance applied, and every unexpected line. | 5 |

### 5.28 Tax categories and e-receipt transmission (FR-EG, revised)

Extends section 5.22.

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-EG-1 | Tax is per product category, never one company-wide rate applied to every line. Standard VAT is 14% under Law 67/2016, but a schedule-taxed good carries its own treatment, so a product's tax category decides its rate and a line may legitimately differ from the line above it. | 4 |
| FR-EG-2 | Tax-inclusive prices are the default: the line's tax is gross minus gross divided by (1 + rate), computed on the line total and rounded once per line, never per unit and never twice. | 5 |
| FR-EG-3 | The e-receipt adapter keeps a transmission state per receipt: pending, sent, accepted, rejected, retry-scheduled. Issuing offline is allowed; transmission is due within 24 hours, and an outage is followed by a batch upload. Each outlet is registered on the platform as a POS. | 9 |
| FR-EG-4 | The documents do not claim compliance. The adapter and its state exist so the switch can be turned on, and the question of whether this client falls inside a mandated phase is on the decision list for the owner or his accountant. | 9 |

### 5.29 Cash handling (FR-CASH, revised)

Extends section 5.12.

| Id | Requirement | Phase |
| --- | --- | --- |
| FR-CASH-1 | Cash rounding applies to cash tender only. The rounded amount and the difference are shown before the payment is confirmed, and the difference posts to a rounding account, never to sales. | 4 |
| FR-CASH-2 | The cash count at close is blind: the expected amount is hidden until the cashier submits the counted amount. The variance and any approval are supervisor-only. | 4 |
| FR-CASH-3 | An X report (mid-shift, non-closing: sales, refunds, voids, drawer opens, expected cash) can be printed without closing the session. | 4 |
| FR-CASH-4 | A crashed terminal leaves its session open. The rule: the session is recovered by a supervisor on the same terminal, which closes the orphaned session with the movements recorded up to the last heartbeat, flags it as recovered, and requires a cash count. A terminal that reconnects with a stale session never silently continues it. | 4 |

## 6. Non-functional requirements

### 6.1 Performance targets (to be proven, not asserted)

| Metric | Target | How it is proven |
| --- | --- | --- |
| Barcode resolve to cart line (terminal, warm cache) | p95 ≤ 100 ms | Load script against the local API with a 30,000 product catalog, and an instrumented POS timing log |
| Checkout commit (invoice, stock, payments, ledger) | p95 ≤ 250 ms at 8 concurrent terminals | Load test with realistic carts, 5 to 25 lines |
| Product search as you type | first results ≤ 300 ms, no API call per keystroke | Frontend budget and a recorded measurement |
| Dashboard load with one year of data | ≤ 2 s server time | Seeded dataset, measured |
| Report page | ≤ 2 s per page of 50 rows, totals ≤ 4 s | Seeded dataset, measured |
| Startup of the POS client | ≤ 5 s to a usable cart | Stopwatch on the target machine |

Every number above is a target for Phase 2 and later. Nothing in this document claims a measured result.

### 6.2 Capacity assumptions (to confirm with the owner, decision D-10)

Designed for: up to 5 warehouses, up to 12 terminals, 2,000 invoices a day, 60,000 products, 5 years of history online. The database design and the reporting layer must stay usable at twice that.

### 6.3 Reliability

- One sale is one transaction. A failure leaves either a complete sale or nothing.
- No silent data loss on crash: the POS journal and the server write-ahead log cover it.
- Backup runs on a schedule without a user present, and a restore has been tested.

### 6.4 Maintainability

- Business rules live in the Domain and Application layers, one place each.
- A new report or screen must not require touching pricing or stock code.
- Migrations only, never manual schema edits.

### 6.5 Usability and language

- Arabic first, mirrored, no leftover English in Arabic mode (owner's standing rule).
- Learning time for a cashier: one shift with a printed shortcut card.
- Errors say what happened and what to do, in Arabic, with a stable code for support.

### 6.6 Accessibility

Keyboard-only operation of the POS, visible focus, contrast checked in light and dark, axe scan on the web app with zero serious violations, as the Pharmacy build already does.

## 7. Data requirements

- All money and quantity columns are decimal with explicit precision: quantities `numeric(18,4)`, unit prices `numeric(18,4)`, amounts `numeric(18,2)`. No floating point anywhere in the stack, including the desktop client.
- Issued documents are immutable. Corrections are reversals.
- Audit rows are retained per the owner's setting, default 365 days, with an explicit "never delete" option.
- Personal data kept to what a sale needs: customer name, phone, address. No national ids unless the owner asks.

## 8. External interfaces

| Interface | Direction | Notes |
| --- | --- | --- |
| Barcode scanner (USB HID keyboard wedge) | in | No driver; the client captures keystrokes and a terminator |
| Receipt printer (ESC/POS, 58/80 mm) | out | Via driver or raw socket; Arabic needs code page 1256/864 or bitmap rendering |
| Label printer (ZPL, TSPL) | out | Template per size, preview before print |
| Cash drawer | out | Printer kick pulse, or serial |
| Weighing scale | in/out | Serial protocol per model; barcode label parser |
| Customer display | out | Second screen window or serial pole display |
| Egyptian Tax Authority | out | Phase 10, adapter behind an interface, queued offline |
| Excel and PDF export | out | Reports and catalog |
| Cloud backup destination | out | Optional, encrypted before upload |

## 9. Constraints and assumptions

- The shop has a wired or reliable Wi-Fi LAN, one server machine that stays on, and a UPS. Without a UPS the power-loss paths in section 5.19 are the normal case, not the exception.
- Windows on the terminals. The server may be Windows or Linux.
- Internet is optional. Anything that needs it (cloud backup, e-receipt submission, remote support) queues and retries.
- The owner supplies real hardware and one sample label per scale and label printer before Phase 8 can be verified.
- Arabic receipt printing is a known hard part and is scheduled as its own risk in `DEVELOPMENT_ROADMAP.md`, not assumed to work.

## 10. Screens and navigation

The web app navigation is one typed data file that drives the sidebar, the top bar, breadcrumbs, page titles and route guards. Order follows the owner's rule: daily screens first, setup screens later, administration last.

```
Home (Dashboard)
Operations      POS (web), Sales, Returns, Suspended sales, Cashier sessions
Inventory       Products, Categories, Units, Barcodes, Labels, Warehouses, Stock,
                Transfers, Counts, Adjustments, Batches and expiry
Purchasing      Suppliers, Purchase orders, Goods receipts, Purchase invoices,
                Purchase returns, Supplier payments
Customers       Customers, Credit accounts, Receipts, Statements
Finance         Cashboxes, Expenses, Revenue, Receivables, Payables, Journal,
                Profit and loss, Cash flow
Reports         Sales, Inventory, Financial, Audit reports
Administration  Users, Permissions, Screen access, Terminals, Devices,
                Backups, Audit log, Branding, System settings
```

Key POS screen layout (text wireframe; pixel design comes in Phase 2 with the design system page):

```
+--------------------------------------------------------------+
| terminal  warehouse  cashier  shift        clock   lock     |
+---------------------------------------+----------------------+
| scan / search  [____________________] | line list            |
| results (arrow keys, Enter to add)    | name  unit  qty  tot |
|                                       | ...                  |
|                                       |                      |
+---------------------------------------+----------------------+
| customer  | sales type | items | subtotal | discount | tax   |
|           |            |       | TOTAL (large)                 |
+---------------------------------------+----------------------+
| F2 search  F4 qty  F6 discount  F8 hold  F9 pay  F10 print    |
+--------------------------------------------------------------+
```

## 11. Acceptance and traceability

- Every FR above maps to a phase in `DEVELOPMENT_ROADMAP.md`.
- A phase closes only with: build green, migrations applied, unit and integration tests green, the real workflow walked through on a real database, documentation updated, and a written list of what was not verified.
- The end-to-end scenario in the business prompt section 28 (add product, add barcode, receive 100, generate an internal barcode, print a label, scan, sell 5 retail, sell 20 wholesale, return 2, check stock, cashbox, reports, profit) is the release acceptance test for Phases 3 to 5 together.

## 12. Open decisions

The decisions only the owner can make are listed in `DEVELOPMENT_ROADMAP.md` section 6 and repeated at the end of `BUSINESS_RULES.md`. Nothing in Phase 1 blocks on them except the database engine, which blocks Phase 2.

## 13. Where this specification departs from the prompt, and why

| Prompt asks for | What this document says | Reason |
| --- | --- | --- |
| "Latest stable versions" | .NET 10 LTS and Angular 22.3, the versions the Pharmacy repo runs and records as current | One stack across both projects, and .NET 11 is short-term support whose hosting support is not confirmed |
| A Windows desktop app | WPF on .NET 10, verified by build and ViewModel tests on a Windows CI runner; visual and hardware verification needs the owner's machine | WPF cannot be run in the build environment, and pretending otherwise would be a false claim |
| Offline sales on several terminals | Shadow mode with per-terminal stock reservations and a reconciliation report, and the owner chooses whether it is enabled at all | Unrestricted offline selling across terminals is how stock silently goes wrong |
| "Net profit where accounting data permits" | A general ledger is built, so net profit is real; until Phase 5 the card is absent | A profit number that mixes cash and revenue is worse than no number |
| Phase 1 includes UI/UX wireframes | Screen inventory, navigation map and POS wireframe here; pixel design in Phase 2 | Wireframes without the design tokens already proven in the Pharmacy would be guesswork |
