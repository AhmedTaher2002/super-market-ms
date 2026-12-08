# API Specification

**Project:** Enterprise Supermarket Management System
**Phase:** 1 (contract design). Implementation follows in Phase 2 onward, module by module.
**Audience:** the Angular dashboard, the WPF POS client, and any future integration.

## 1. Conventions

| Topic | Rule |
| --- | --- |
| Base path | `/api/v1` |
| Format | JSON, `camelCase` properties, UTF-8, `application/json` |
| Dates | ISO 8601 UTC with `Z` for timestamps; `yyyy-MM-dd` for business dates |
| Money | Numbers with at most 4 decimals on prices and 2 on amounts. The client never rounds for display only: it formats what the server sent |
| Paging | `?pageNumber=1&pageSize=50` returns `{ "items": [...], "totalCount": 1234, "pageNumber": 1, "pageSize": 50, "totalPages": 25 }` |
| Sorting | `?sort=name` or `?sort=-issuedAt` (minus is descending), whitelisted per endpoint |
| Filtering | Explicit query parameters per endpoint (`warehouseId`, `from`, `to`, `status`, `q`), never a free-form query language |
| Errors | RFC 7807 problem JSON plus `code` (stable, for support) and `message` (Arabic, user-facing). `errors` holds field messages for validation |
| Correlation | Every response carries `X-Correlation-Id`; clients may send one |
| Idempotency | `Idempotency-Key` header required on every POST that creates a document; a repeat returns the first result with `200` and the same body |
| Concurrency | `ETag` on mutable master records; `If-Match` required on PUT, `409` on mismatch |
| Auth | `Authorization: Bearer <access token>`; refresh through `POST /api/v1/auth/refresh` |
| Rate limits | Authentication: 10 per minute per IP. Barcode resolve: 600 per minute per terminal. Everything else: 300 per minute per user |
| Versioning | Additive changes within v1. A breaking change means `/api/v2` for the affected module, with v1 kept for one release cycle |
| OpenAPI | Swagger UI in non-production only, with XML docs; the endpoint list in this document is kept current |

### Status codes

| Code | Meaning here |
| --- | --- |
| 200 | Success with a body |
| 201 | Created, with `Location` |
| 204 | Success, no body |
| 400 | Validation failed (`code = validation_failed`, field list) |
| 401 | Missing or expired token |
| 403 | Authenticated but not allowed (`code = forbidden` or `permission_required`) |
| 404 | Not found or not visible to this user |
| 409 | Business conflict: insufficient stock, duplicate idempotency with different payload, stale ETag, invalid state transition, credit exceeded |
| 422 | Rule refused the request with a domain code (`code = domain_rule`, for example `expired_batch`) |
| 429 | Rate limited, with `Retry-After` |
| 500 | Unexpected; no stack trace, correlation id in the body |

### Error body

```json
{
  "type": "https://supermarket.local/errors/insufficient-stock",
  "title": "الكمية غير كافية",
  "status": 409,
  "code": "insufficient_stock",
  "message": "الكمية المتاحة من \"لبن جهينة 1 لتر\" في مخزن الصالة 3 قطع، والمطلوب 5.",
  "details": { "productId": 1042, "available": 3, "requested": 5 },
  "correlationId": "0f8f0d0c9a1e4c6b"
}
```

## 2. Endpoint catalogue

Permissions are the fine-grained keys; the role matrix decides who holds them by default. Every endpoint also requires authentication unless marked public.

### 2.1 Authentication and session

| Method | Path | Purpose | Permission | Notes |
| --- | --- | --- | --- | --- |
| POST | `/auth/login` | Sign in by username or email | public | 403 with one generic message for any failure; lockout after 5 |
| POST | `/auth/refresh` | Rotate refresh token | public | Reuse revokes the family |
| POST | `/auth/logout` | Revoke the current refresh token | any | |
| GET | `/auth/sessions` | List my sessions | any | |
| DELETE | `/auth/sessions/{id}` | Revoke one session | any | |
| POST | `/auth/change-password` | Change my password | any | Requires current password, ends other sessions |
| POST | `/auth/forgot-password` | Request a reset link | public | Same response whether the account exists |
| POST | `/auth/reset-password` | Reset with a token | public | |
| GET | `/auth/setup/status` | Is first-run setup still open | public | |
| POST | `/auth/setup` | Create the first Owner | public + setup token | Refuses once an Owner exists |
| GET | `/me` | My profile, role, permissions, hidden screens, licence limits | any | Feeds the client's navigation filter and the grant screen |
| GET/PUT | `/platform/license` | Read or set the seat count | Super Admin only | Lowering below active users is refused with the list |
| GET/PUT | `/platform/permission-ceiling` | Read or set the grantable keys | Super Admin only | Lowering withdraws the excess grants on the next request |
| POST | `/platform/owner` | Create the Owner account | Super Admin only | Refused once an Owner exists |
| POST | `/platform/owner/{id}/disable`, `/enable` | Disable or replace the Owner | Super Admin only | Audited |
| GET | `/platform/settings` | Installation name, id, version, licence state | Super Admin only | |
| GET | `/platform/license-events` | Licensing history | Super Admin only | Append-only |

### 2.2 Administration

| Method | Path | Purpose | Permission |
| --- | --- | --- | --- |
| GET/POST | `/users` | List, create | `admin.users` |
| GET/PUT | `/users/{id}` | Read, update | `admin.users` |
| POST | `/users/{id}/activate`, `/deactivate` | Enable or disable | `admin.users` |
| POST | `/users/{id}/reset-password` | Force a reset | `admin.users` |
| GET/PUT | `/users/{id}/permissions` | Read and set per-user grants | `admin.permissions` |
| GET | `/permissions` | Registry with Arabic labels, grouped by area | `admin.permissions` |
| GET/PUT | `/screen-access` | Hidden screens per user or role | `admin.screens` |
| GET | `/audit` | Search the audit log | `admin.audit` |
| GET | `/audit/verify` | Walk and verify the hash chain | `admin.audit` |
| GET/PUT | `/settings/audit-retention` | Retention mode and days | `owner.settings` |
| GET/PUT | `/settings/business` | Business settings | `owner.settings` |
| GET/PUT | `/settings/tax` | Tax categories and rates | `finance.settings` |

### 2.3 Backup

| Method | Path | Purpose | Permission |
| --- | --- | --- | --- |
| GET/PUT | `/backups/settings` | Mode, schedule, retention, destinations | `owner.backup` |
| GET | `/backups/dashboard` | Last backup, next run, destination health, key status | `owner.backup` |
| GET | `/backups` | History with filters and paging | `owner.backup` |
| POST | `/backups` | Run a manual backup now | `owner.backup` |
| DELETE | `/backups/{id}` | Delete a backup from every destination | `owner.backup` |
| POST | `/backups/restore-preview` | Returns the typed phrase and the safety checks | `owner.backup` |
| POST | `/backups/{id}/restore` | Restore, with the phrase | `owner.backup` |
| GET/POST | `/backups/destinations` | List, add | `owner.backup` |
| POST | `/backups/destinations/{id}/test` | Test connectivity | `owner.backup` |
| GET | `/backups/key` | Key status | `owner.backup` |
| POST | `/backups/key/reveal`, `/rotate`, `/ensure` | Key actions, password required | `owner.backup` |

### 2.4 Products, units, barcodes

| Method | Path | Purpose | Permission |
| --- | --- | --- | --- |
| GET | `/products` | Paged list with filters (category, brand, active, low stock, q) | `products.view` |
| GET | `/products/{id}` | Detail with units, barcodes, prices per warehouse | `products.view` |
| POST/PUT | `/products` | Create, update | `products.edit` |
| POST | `/products/{id}/archive` | Soft delete | `products.edit` |
| GET | `/products/{id}/stock` | Balances per warehouse, batches, reserved | `inventory.view` |
| GET | `/products/search?q=` | Type-ahead search, max 20, weighted prefix match | `pos.sell` |
| POST | `/products/import` | Dry-run or commit a CSV/XLSX import | `products.import` |
| GET | `/products/export` | Export the catalog | `products.view` |
| GET/POST/PUT | `/categories`, `/brands`, `/manufacturers`, `/units` | Master data | `products.edit` |
| GET | `/barcodes/{value}` | Resolve a barcode to product, unit, price, tax, stock | `pos.sell` |
| POST | `/barcodes` | Attach a barcode to a unit | `products.edit` |
| POST | `/barcodes/generate` | Generate internal barcodes for product and unit | `products.edit` |
| POST | `/barcodes/print` | Queue a label print job | `products.print-labels` |
| GET | `/barcodes/print-jobs` | Job history, reprint | `products.print-labels` |
| GET/POST | `/label-templates` | Label templates | `products.print-labels` |

### 2.5 Pricing

| Method | Path | Purpose | Permission |
| --- | --- | --- | --- |
| GET | `/pricing/resolve` | Resolve the price for product, unit, quantity, customer, sales type | `pos.sell` |
| GET/POST/PUT | `/price-lists` | Price lists | `pricing.edit` |
| GET/POST/PUT | `/products/{id}/prices` | Product prices per list and unit | `pricing.edit` |
| GET/POST/PUT | `/products/{id}/tiers` | Quantity tiers | `pricing.edit` |
| GET/POST/PUT | `/promotions` | Promotions | `pricing.edit` |

### 2.6 Warehouses, stock, transfers

| Method | Path | Purpose | Permission |
| --- | --- | --- | --- |
| GET/POST/PUT | `/warehouses` | Warehouses | `warehouses.edit` |
| GET | `/warehouses/{id}/stock` | Balances with paging and filters | `inventory.view` |
| GET | `/stock/movements` | Movement ledger with filters | `inventory.view` |
| POST | `/stock/adjustments` | Adjustment, damage or expiry write-off | `stock.adjust` |
| POST | `/stock/counts` | Open a count | `stock.count` |
| PUT | `/stock/counts/{id}/items` | Enter counted quantities | `stock.count` |
| POST | `/stock/counts/{id}/approve` | Apply the variance | `stock.count-approve` |
| GET/POST | `/stock/transfers` | List, create draft | `transfers.create` |
| POST | `/stock/transfers/{id}/approve` | Approve (not the requester) | `transfers.approve` |
| POST | `/stock/transfers/{id}/ship` | Ship, moves to in-transit | `transfers.ship` |
| POST | `/stock/transfers/{id}/receive` | Receive with discrepancies | `transfers.receive` |
| GET | `/stock/reservations` | Terminal reservations (diagnostics) | `inventory.view` |

### 2.7 Sales and POS

| Method | Path | Purpose | Permission | Idempotent |
| --- | --- | --- | --- | --- |
| POST | `/sales` | Checkout: one transaction for invoice, lines, payments, stock, journal, cash | `pos.sell` | yes |
| GET | `/sales` | Invoice list with filters | `sales.view` | |
| GET | `/sales/{id}` | Invoice with lines, payments, returns | `sales.view` | |
| POST | `/sales/{id}/returns` | Return against the invoice | `sales.return` | yes |
| POST | `/sales/{id}/payments` | Add a payment to a credit invoice | `sales.payment` | yes |
| POST | `/sales/{id}/cancel` | Cancel with a reversal | `sales.cancel` | yes |
| GET | `/sales/{id}/receipt?format=escpos\|html` | Receipt payload for reprint | `pos.sell` | |
| POST | `/sales/suspended` | Park a cart | `pos.sell` | |
| GET | `/sales/suspended` | List parked carts for the terminal | `pos.sell` | |
| DELETE | `/sales/suspended/{id}` | Discard a parked cart | `pos.sell` | |
| GET | `/pos/bootstrap` | Catalog snapshot, prices, reservation, settings, terminal config | `pos.sell` | |
| POST | `/pos/heartbeat` | Terminal heartbeat and reservation refresh | `pos.sell` | |
| POST | `/pos/offline-sales` | Drain the shadow-mode outbox, one sale per call | `pos.sell` | yes |

### 2.8 Customers and credit

| Method | Path | Purpose | Permission |
| --- | --- | --- | --- |
| GET/POST/PUT | `/customers` | Customers | `customers.edit` |
| GET | `/customers/{id}/statement` | Statement from ledger entries | `customers.view` |
| POST | `/customers/{id}/payments` | Receive a payment | `customers.payment` |
| GET | `/customers/{id}/credit` | Limit, balance, available | `customers.view` |
| POST | `/customers/{id}/credit-override` | Approve above the limit | `customers.credit-override` |

### 2.9 Cashier sessions and cashboxes

| Method | Path | Purpose | Permission |
| --- | --- | --- | --- |
| POST | `/cash-sessions/open` | Open a shift with opening cash | `pos.session` |
| POST | `/cash-sessions/{id}/close` | Close with counted cash and variance reason | `pos.session` |
| GET | `/cash-sessions/{id}/summary` | Expected cash, sales, refunds, movements | `pos.session` |
| GET | `/cash-sessions` | Session history | `cash.view` |
| POST | `/cash-sessions/{id}/movements` | Expense, withdrawal, deposit | `cash.move` |
| GET/POST/PUT | `/cashboxes` | Cashboxes | `cash.manage` |
| GET | `/cashboxes/{id}/statement` | Movements and balance | `cash.view` |

### 2.10 Purchasing

| Method | Path | Purpose | Permission |
| --- | --- | --- | --- |
| GET/POST/PUT | `/suppliers` | Suppliers | `suppliers.edit` |
| GET | `/suppliers/{id}/statement` | Ledger and balance | `suppliers.view` |
| GET/POST | `/purchase-orders` | List, create | `purchasing.order` |
| POST | `/purchase-orders/{id}/approve` | Approve (not the creator) | `purchasing.approve` |
| POST | `/goods-receipts` | Receive goods (stock increases here) | `purchasing.receive` |
| GET | `/goods-receipts/{id}` | Receipt detail | `purchasing.view` |
| POST | `/purchase-invoices` | Post a supplier invoice | `purchasing.invoice` |
| POST | `/purchase-returns` | Return to supplier | `purchasing.return` |
| POST | `/supplier-payments` | Pay a supplier | `purchasing.payment` |

### 2.11 Finance

| Method | Path | Purpose | Permission |
| --- | --- | --- | --- |
| GET/POST | `/expenses` | Expenses | `finance.expense` |
| GET | `/finance/trial-balance` | Trial balance for a period | `finance.view` |
| GET | `/finance/profit-loss` | Profit and loss | `finance.profit` |
| GET | `/finance/cash-flow` | Cash flow | `finance.view` |
| GET | `/finance/receivables`, `/payables` | Balances | `finance.view` |
| GET | `/finance/journal` | Journal entries with lines | `finance.view` |

### 2.12 Reports

| Method | Path | Purpose | Permission |
| --- | --- | --- | --- |
| GET | `/reports/sales` | Sales summary by any dimension | `reports.sales` |
| GET | `/reports/sales/detail` | Line-level detail for drill-down | `reports.sales` |
| GET | `/reports/profit` | Gross and net profit | `reports.profit` |
| GET | `/reports/inventory` | Balances and valuation | `reports.inventory` |
| GET | `/reports/expiry` | Expiring and expired | `reports.inventory` |
| GET | `/reports/movements` | Stock movement summary | `reports.inventory` |
| GET | `/reports/cashiers` | Cashier performance and variances | `reports.sales` |
| GET | `/reports/export?kind=&format=xlsx\|pdf` | Export the current report | same as the report |
| GET | `/reports/dashboard` | Dashboard payload for a period and filter set | `reports.dashboard` |

### 2.13 Terminals, devices and real-time

| Method | Path | Purpose | Permission |
| --- | --- | --- | --- |
| GET/POST/PUT | `/terminals` | Terminal records | `admin.terminals` |
| POST | `/terminals/{id}/rotate-key` | New device key | `admin.terminals` |
| GET | `/terminals/status` | Heartbeats, version, shadow mode, pending outbox | `admin.terminals` |
| GET/PUT | `/devices` | Device configuration per terminal | `admin.devices` |
| POST | `/devices/{id}/test` | Test print, read weight, open drawer | `admin.devices` |
| GET | `/reconciliation/conflicts` | Shadow-mode conflicts | `inventory.view` |
| POST | `/reconciliation/conflicts/{id}/resolve` | Accept, adjust or return | `inventory.approve` |
| WS | `/hubs/operations` | SignalR: sale posted, low stock, transfer awaiting approval, backup finished, terminal offline | per group |

## 3. The two contracts that matter most

### 3.1 Checkout

`POST /api/v1/sales` with `Idempotency-Key`.

```json
{
  "terminalId": 3,
  "warehouseId": 2,
  "cashierSessionId": 811,
  "customerId": null,
  "salesType": "Retail",
  "lines": [
    { "productId": 1042, "productUnitId": 7, "quantity": 2, "unitPrice": null, "discountPercent": 0 },
    { "productId": 2210, "productUnitId": 11, "quantity": 0.75, "unitPrice": null, "discountPercent": 5 }
  ],
  "invoiceDiscount": 0,
  "payments": [
    { "method": "Cash", "amount": 50.00 },
    { "method": "Card", "amount": 38.25, "reference": "AUTH-778812" }
  ],
  "note": null
}
```

Rules the endpoint enforces, all in one transaction: unit and conversion valid for the product; price resolved by the engine and `unitPrice` only honoured for a permission holder; stock available in the selling warehouse; expired batches excluded; payments plus credit equal the total; the session is open and belongs to the cashier and terminal; idempotency key unused.

Response `201`:

```json
{
  "id": 90412,
  "publicId": "3f6a1e40-8f3c-4a4e-9a1b-6f7b2c9d1e55",
  "number": "T03-202612-000412",
  "total": 88.25,
  "paidTotal": 88.25,
  "changeTotal": 0,
  "taxTotal": 10.83,
  "lines": [ { "lineNumber": 1, "productNameAr": "لبن جهينة 1 لتر", "unitPrice": 32.50, "quantity": 2, "lineTotal": 65.00, "priceRuleApplied": "RetailDefault" } ],
  "receipt": { "printToken": "..." }
}
```

### 3.2 Barcode resolve

`GET /api/v1/barcodes/6221031001234` returns everything the POS needs in one round trip, so a scan is not a chain of requests:

```json
{
  "productId": 1042,
  "productUnitId": 7,
  "nameAr": "لبن جهينة 1 لتر",
  "nameEn": "Juhayna Milk 1L",
  "unitNameAr": "علبة",
  "factorToBase": 1,
  "prices": { "retail": 32.50, "semiWholesale": 31.00, "wholesale": 29.75 },
  "taxRate": 14.00,
  "stockInWarehouse": 24.0,
  "tracksBatches": true,
  "nearestExpiry": "2027-03-01",
  "imageUrl": "/media/products/1042.webp",
  "allowed": true
}
```

## 4. Client responsibilities

- The Angular dashboard and the WPF client both send `Idempotency-Key` on every document-creating POST, generated before the first attempt and reused across retries, including after a restart.
- Neither client computes tax, discount approval, credit decisions or stock. They display what the server returns; a locally computed total is a preview and is replaced by the server's numbers.
- Both clients handle 409 and 422 by showing the server's Arabic message next to the action, never a generic "something went wrong".
- The POS treats a network failure (no response) as retryable, and a server refusal (4xx) as final.

## 5. Not in this contract

- No GraphQL and no RPC-style endpoints. The reporting needs are served by a small number of typed report endpoints.
- No public API for third parties in the first release. If wholesale customers ever need ordering, that is a separate, authenticated surface with its own scope.
- No file uploads except product images and import files, both size-limited and type-checked.

## 6. Revision R1: contracts that changed

### 6.1 Barcode resolve (supersedes 3.2)

`POST /api/v1/pos/resolve` — the branch order is now explicit and the prefix check comes first.

```
1. read the scanned value
2. if a length-and-prefix match hits an enabled ScaleBarcodeFormats row for this store:
      parse PLU, weight or price digits, check digit
      return { kind: "scale", formatId, plu, productId, weightGrams, labelPrice }
      - unknown PLU, or a PLU whose product is not sold by weight -> 422 scale_plu_unmapped
3. else look up ProductBarcodes.Value (unique seek)
      hit  -> { kind: "barcode", productId, unitId, quantity }
4. else 404 barcode_not_found
```

The response also carries `taxCategoryId` and `price`, so the terminal does not compute either. A scale label is never inserted into `ProductBarcodes`, because its value changes with every pack.

### 6.2 Scale formats (new, Phase 4)

`GET/POST/PUT /api/v1/scale-formats` — CRUD over `ScaleBarcodeFormats`, per store, with `POST /api/v1/scale-formats/{id}/validate` accepting a sample label string and returning the parsed result without enabling the format.

### 6.3 Returns (extended, Phase 4)

| Endpoint | Notes |
| --- | --- |
| `POST /api/v1/sales-returns` | Path A, with the original invoice reference |
| `POST /api/v1/sales-returns/no-receipt` | Path B: item, quantity, pricing rule applied, `reasonCodeId`, tender (`cash` or `store-credit`), supervisor approval token when above the role limit |
| `GET /api/v1/sales-returns/{id}` | Returns the tender breakdown from `SalesReturnPayments` |

### 6.4 Oversight (new, Phase 4)

`GET /api/v1/oversight/daily?date=&cashierId=` returns the ranked rows with their documents; `GET /api/v1/reason-codes` and `POST /api/v1/reason-codes` manage the list. Reason codes are required parameters on override, above-limit discount, no-receipt refund and no-sale open, and a missing code is a 422 `reason_required`, not a warning.

### 6.5 Counts, receiving, cash (extended)

`POST /api/v1/stock-counts` takes `freezeWarehouse` and records `snapshotAt`; `GET /api/v1/stock-counts/{id}/variance` returns snapshot, movements and counted quantity per line. Receiving accepts `unexpectedLines` and `overReceiptReason`, refusing above tolerance without a permission. `POST /api/v1/cash-sessions/{id}/x-report` prints without closing, `POST /api/v1/cash-sessions/{id}/recover` closes a crashed session as a supervisor. `GET /api/v1/reports/cash-movements` replaces the cash flow statement.
