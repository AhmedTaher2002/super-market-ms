# Database Design

**Project:** Enterprise Supermarket Management System
**Phase:** 1 (design). This schema is the target for the Phase 2 migrations onward.
**Engine:** SQL Server 2022 (Express on the shop server, the host's SQL Server for the demo), with SQLite for automated tests, the same pairing the Pharmacy project uses.

## 1. Principles

1. **One business.** No `CompanyId` or `TenantId` anywhere. `BusinessSettings` is a single row. Warehouses are locations inside the one business. The licensing layer (seats and permission ceiling) is two single-row tables and a ceiling list, not a tenant model.
2. **Documents are immutable.** An issued invoice, return, receipt, movement or journal line is never updated or deleted. Corrections are new documents.
3. **Money and quantities are decimal.** `numeric(18,4)` for quantities and unit prices, `numeric(18,2)` for amounts. No `float`, no `real`, no `money` type, in the database or in any client.
4. **Every balance has a ledger.** `WarehouseProductBalances` is a cache; `StockMovements` is the record. A drift check runs nightly.
5. **Every financial event has two sides.** Journal lines balance per posting.
6. **Master data can be soft-deleted; documents cannot.** `IsDeleted` plus a global query filter on master data only.
7. **Every table carries `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`** (nullable for system rows), filled by an interceptor. Mutable master data also carries `RowVersion`.
8. **Natural keys are unique by index:** barcode, SKU, warehouse code, invoice number per terminal, username, role code.

## 2. Naming and types

| Concern | Convention |
| --- | --- |
| Tables | plural PascalCase (`SalesInvoices`, `StockMovements`) |
| Primary keys | `Id int identity` |
| External identifiers | `PublicId uniqueidentifier` on documents a client may hold across a restart (invoice, return, transfer, receipt) |
| Foreign keys | `XxxId`, real foreign keys on owned rows; no orphan-by-convention columns except where a reference is genuinely polymorphic (`AuditLog.EntityId`) |
| Dates | `datetime2(3)` in UTC, plus `BusinessDate date` on documents that are reported by shop day |
| Money | `numeric(18,2)`; unit prices `numeric(18,4)`; quantities `numeric(18,4)`; conversion factors `numeric(18,6)`; percentages `numeric(9,4)` |
| Booleans | `bit`, nullable only when the third state means something |
| Enums | short `varchar` code where reports read it (`SalesType = 'Wholesale'`), `int` plus check constraint where they do not |
| Free text | `nvarchar` everywhere, never `varchar`, because Arabic |
| Concurrency | `rowversion` on mutable master data |
| Soft delete | `IsDeleted bit`, `DeletedAt`, `DeletedBy` |

## 3. Entity groups

Sixty-one tables. Each entry names the table, its purpose, and the columns that matter beyond the standard audit columns.

### 3.1 Organization

| Table | Purpose and key columns |
| --- | --- |
| `BusinessSettings` | Single row. Legal name, trade name, tax registration number, address, phone, logo, currency (`EGP`), default tax rate, negative stock allowed, shadow mode allowed, receipt footer, business day start hour, fiscal year start month, language defaults |
| `Warehouses` | `Code` unique, `NameAr`, `NameEn`, `Type` (Main, SalesFloor, Cold, Reserve, Transit), `Address`, `ResponsibleUserId`, `IsActive`, `IsSellable` |
| `Terminals` | `Code` unique, `Name`, `WarehouseId`, `DefaultCashboxId`, `DeviceKeyHash`, `LastSeenAt`, `AppVersion`, `ShadowModeEnabled`, `PrinterConfigId` |
| `Devices` | `TerminalId`, `Kind` (Scanner, ReceiptPrinter, LabelPrinter, Drawer, Scale, Display), `Adapter`, `SettingsJson`, `IsActive`, `LastTestedAt`, `LastTestResult` |
| `PrinterConfigurations` | `Name`, `Kind`, `Connection` (Windows driver, network host:port, serial), `PaperWidthMm`, `CodePage`, `TemplateId` |
| `BarcodeLabelTemplates` | `Name`, `WidthMm`, `HeightMm`, `Language`, `LayoutJson`, `IsDefault` |
| `BarcodePrintJobs` | `RequestedByUserId`, `TemplateId`, `PayloadJson`, `ItemCount`, `Status`, `CreatedAt` |
| `FiscalPeriods` | `Year`, `StartDate`, `EndDate`, `IsClosed`, `ClosedBy`, `ClosedAt` |

### 3.2 Users and security

| Table | Purpose and key columns |
| --- | --- |
| `Users` | `Username` unique, `Email` unique, `PasswordHash`, `PasswordSalt`, `Iterations`, `FullName`, `Phone`, `RoleCode`, `WarehouseId` nullable, `IsActive`, `MustChangePassword`, `FailedAttempts`, `LockedUntil`, `LastLoginAt` |
| `Roles` | Seeded from code: `Code` unique, `NameAr`, `NameEn`, `IsSystem` |
| `Permissions` | Registry mirror of code: `Key` unique (for example `sales.price-override`), `Area`, `LabelAr`, `DescriptionAr` |
| `UserPermissions` | `UserId`, `PermissionKey`, `GrantedByUserId`, `GrantedAt`, `ExpiresAt` nullable. Unique on (UserId, PermissionKey) |
| `RolePermissions` | Default grants per role, seeded from the role matrix |
| `HiddenScreens` | `Scope` (User or Role), `ScopeId`, `ScreenKey`. One row per hidden screen |
| `RefreshTokens` | `UserId`, `TokenHash`, `FamilyId`, `ExpiresAt`, `RevokedAt`, `ReplacedByTokenHash`, `CreatedByIp`, `UserAgent` |
| `AuditLogs` | `UserId` nullable, `RoleCode`, `Action`, `EntityType`, `EntityId`, `Summary`, `DetailsJson`, `PrevHash`, `Hash`, `CreatedAt`, `CorrelationId`. Append-only |
| `AuditRetentionSettings` | Single row: `Mode` (Days, Never), `Days`, `UpdatedBy`, `UpdatedAt` |
| `LoginAttempts` | `UsernameOrEmail`, `Succeeded`, `Ip`, `At` |
| `SetupTokens` | `TokenHash`, `UsedAt`, `ExpiresAt`, used only for first-run |
| `Installations` | Single row: `PublicId`, `Name`, `SuperAdminUserId`, `CreatedAt`. Identifies this installation for the licence and for backup headers |
| `Licenses` | Single row: `SeatCount`, `IssuedAt`, `Note`, `UpdatedByUserId`, `UpdatedAt`, `RowVersion`. The seat ceiling and nothing else: no tenant, no per-company row |
| `PermissionCeilings` | `PermissionKey` unique. The keys the Owner may grant. Absence of a row means the Owner cannot grant that key |
| `LicenseEvents` | `Kind` (SeatsChanged, CeilingChanged, OwnerCreated, OwnerDisabled), `Before`, `After`, `ActorUserId`, `At`, `Note`. Append-only, read by the Super Admin only |

### 3.3 Products and pricing

| Table | Purpose and key columns |
| --- | --- |
| `Categories` | `ParentId` nullable (unlimited depth), `NameAr`, `NameEn`, `Code`, `SortOrder`, `IsActive` |
| `Brands` | `NameAr`, `NameEn`, `ManufacturerId` nullable |
| `Manufacturers` | `NameAr`, `NameEn`, `Country` |
| `Products` | `Sku` unique, `NameAr`, `NameEn`, `DescriptionAr`, `CategoryId`, `BrandId`, `ManufacturerId`, `BaseUnitId`, `PurchaseUnitId`, `TaxCategoryId`, `ImagePath`, `TracksBatches`, `TracksExpiry`, `MinStock`, `MaxStock`, `ReorderLevel`, `IsWeighed`, `IsActive`, `ParentProductId` nullable (variant parent), `VariantLabel` |
| `ProductUnits` | `ProductId`, `UnitId`, `FactorToBase numeric(18,6)`, `IsDefaultSellingUnit`, `MinQuantity`, `AllowsFractions` |
| `Units` | `Code`, `NameAr`, `NameEn`, `Kind` (Count, Weight, Volume) |
| `ProductBarcodes` | `ProductId`, `ProductUnitId`, `Value` unique, `Type` (EAN13, EAN8, UPCA, Code128, Code39, QR, Internal, Scale), `Source` (Manufacturer, Internal), `IsPrimary`, `IsActive` |
| `PriceLists` | `Name`, `CustomerType` nullable, `IsDefault`, `ValidFrom`, `ValidTo`, `IsActive` |
| `ProductPrices` | `ProductId`, `ProductUnitId`, `PriceListId`, `Price numeric(18,4)`, `MinQuantity`, `ValidFrom`, `ValidTo`. Unique on (ProductId, ProductUnitId, PriceListId, MinQuantity, ValidFrom) |
| `QuantityPriceTiers` | `ProductId`, `ProductUnitId`, `FromQuantity`, `ToQuantity`, `Price`, `SalesType` nullable |
| `Promotions` | `Name`, `ProductId` nullable, `CategoryId` nullable, `PercentOff` or `FixedPrice`, `StartsAt`, `EndsAt`, `RequiresPermission`, `IsActive` |
| `TaxCategories` | `Name`, `RatePercent numeric(9,4)`, `IsDefault`, `EtaCode` |
| `ProductCosts` | Current weighted average per (ProductId, WarehouseId): `AverageCost`, `LastPurchaseCost`, `UpdatedAt`. Kept apart from stock so cost history stays auditable |

### 3.4 Inventory

| Table | Purpose and key columns |
| --- | --- |
| `WarehouseProductBalances` | `WarehouseId`, `ProductId`, `Quantity numeric(18,4)`, `ReservedQuantity`, `Value numeric(18,4)`, `RowVersion`. Unique on (WarehouseId, ProductId). Check `Quantity >= 0` unless settings allow negative |
| `ProductBatches` | `WarehouseId`, `ProductId`, `BatchNumber`, `ManufacturedOn`, `ExpiresOn`, `Quantity`, `DamagedQuantity`, `UnitCost`. Unique on (WarehouseId, ProductId, BatchNumber) |
| `StockMovements` | `WarehouseId`, `ProductId`, `ProductUnitId`, `QuantityInBaseUnits` (signed), `BatchId` nullable, `Type`, `ReferenceType`, `ReferenceId`, `UnitCost`, `BusinessDate`, `UserId`, `ReasonCode`, `Note`. Append-only |
| `StockTransfers` | `Number` unique, `FromWarehouseId`, `ToWarehouseId`, `Status` (Draft, Approved, Shipped, Received, Cancelled), `RequestedBy`, `ApprovedBy`, `ShippedBy`, `ReceivedBy`, one timestamp per step, `Note` |
| `StockTransferItems` | `TransferId`, `ProductId`, `ProductUnitId`, `RequestedQuantity`, `ShippedQuantity`, `ReceivedQuantity`, `DamagedQuantity`, `DifferenceReason` |
| `InventoryCounts` | `Number`, `WarehouseId`, `Status` (Draft, Counting, Submitted, Approved, Cancelled), `StartedAt`, `ApprovedBy`, `Note` |
| `InventoryCountItems` | `CountId`, `ProductId`, `BatchId` nullable, `SystemQuantity`, `CountedQuantity`, `VarianceReason` |
| `StockAdjustments` | `Number`, `WarehouseId`, `Type` (Adjustment, Damage, Expiry, Opening), `ReasonCode`, `Note`, `ApprovedBy`, `Status` |
| `StockAdjustmentItems` | `AdjustmentId`, `ProductId`, `BatchId` nullable, `Quantity`, `UnitCost` |
| `TerminalStockReservations` | `TerminalId`, `WarehouseId`, `ProductId`, `ReservedQuantity`, `LeasedAt`, `ExpiresAt`. Drives shadow mode |

### 3.5 Sales

| Table | Purpose and key columns |
| --- | --- |
| `SalesInvoices` | `PublicId`, `Number` unique, `TerminalId`, `WarehouseId`, `CashierUserId`, `CashierSessionId`, `CustomerId` nullable, `SalesType`, `PriceListId`, `Subtotal`, `LineDiscountTotal`, `InvoiceDiscount`, `TaxTotal`, `Total`, `PaidTotal`, `CreditTotal`, `ChangeTotal`, `Status` (Issued, PartiallyReturned, Returned, Cancelled), `IdempotencyKey`, `BusinessDate`, `IssuedAt`, `OriginalInvoiceId` nullable, `Note` |
| `SalesInvoiceItems` | `InvoiceId`, `LineNumber`, `ProductId`, `ProductUnitId`, `Quantity`, `FactorToBase`, `QuantityInBaseUnits`, `UnitPrice`, `OriginalUnitPrice`, `PriceRuleApplied`, `DiscountAmount`, `DiscountPercent`, `TaxRate`, `TaxAmount`, `LineTotal`, `UnitCostAtSale`, `BatchId` nullable, `OverrideByUserId` nullable |
| `SalesPayments` | `InvoiceId`, `Method` (Cash, Card, Wallet, Transfer, Credit), `Amount`, `Reference`, `ReceivedByUserId`, `At`, `IdempotencyKey` |
| `SalesReturns` | `PublicId`, `Number`, `OriginalInvoiceId`, `ReasonCode`, `Total`, `TaxTotal`, `RefundMethod`, `Status`, `ApprovedBy`, `At`, `IdempotencyKey` |
| `SalesReturnItems` | `ReturnId`, `OriginalItemId`, `ProductId`, `Quantity`, `UnitPrice`, `TaxAmount`, `LineTotal`, `Restock`, `BatchId` nullable |
| `SuspendedSales` | `PublicId`, `TerminalId`, `CashierUserId`, `PayloadJson`, `Total`, `CustomerId` nullable, `CreatedAt`, `ResumedAt` |

### 3.6 Purchasing

| Table | Purpose and key columns |
| --- | --- |
| `Suppliers` | `Code` unique, `Name`, `Phone`, `Email`, `Address`, `TaxNumber`, `PaymentTermsDays`, `OpeningBalance`, `IsActive` |
| `PurchaseOrders` | `Number`, `SupplierId`, `WarehouseId`, `Status` (Draft, Approved, PartiallyReceived, Received, Cancelled), `ExpectedDate`, totals, `RequestedBy`, `ApprovedBy`, `Note` |
| `PurchaseOrderItems` | `OrderId`, `ProductId`, `ProductUnitId`, `Quantity`, `UnitPrice`, `TaxRate`, `ReceivedQuantity` |
| `GoodsReceipts` | `PublicId`, `Number`, `PurchaseOrderId` nullable, `SupplierId`, `WarehouseId`, `ReceivedBy`, `ReceivedAt`, `Status`, `IdempotencyKey`, `Note` |
| `GoodsReceiptItems` | `ReceiptId`, `ProductId`, `ProductUnitId`, `Quantity`, `UnitCost`, `BatchNumber`, `ExpiresOn`, `TaxAmount`, `LandedCostShare` |
| `PurchaseInvoices` | `Number`, `SupplierInvoiceNumber`, `SupplierId`, `ReceiptId` nullable, `InvoiceDate`, `DueDate`, `Subtotal`, `TaxTotal`, `Total`, `Status`, `PostedAt` |
| `PurchaseInvoiceItems` | `InvoiceId`, `ProductId`, `Quantity`, `UnitCost`, `TaxAmount`, `LineTotal` |
| `PurchaseReturns` | `Number`, `SupplierId`, `ReceiptId` nullable, `ReasonCode`, `Total`, `Status`, `PostedAt` |
| `PurchaseReturnItems` | `ReturnId`, `ProductId`, `BatchId` nullable, `Quantity`, `UnitCost` |
| `SupplierPayments` | `SupplierId`, `Amount`, `Method`, `Reference`, `PaidBy`, `PaidAt`, `IdempotencyKey` |
| `SupplierLedgerEntries` | `SupplierId`, `Type` (Invoice, Payment, Return, Opening), `DocumentId`, `Debit`, `Credit`, `RunningBalance`, `At` |

### 3.7 Customers

| Table | Purpose and key columns |
| --- | --- |
| `CustomerTypes` | `Code` (Retail, SemiWholesale, Wholesale, VIP, Credit), `NameAr`, `DefaultPriceListId`, `AllowCredit`, `DefaultCreditLimit` |
| `Customers` | `Code` unique, `Name`, `Phone` indexed, `Address`, `CustomerTypeId`, `PriceListId` nullable, `CreditLimit`, `OpeningBalance`, `CurrentBalance`, `IsActive`, `Note` |
| `CustomerLedgerEntries` | `CustomerId`, `Type` (Sale, Return, Payment, Opening, Adjustment), `DocumentId`, `Debit`, `Credit`, `RunningBalance`, `At`. The balance is derived, never typed |
| `CustomerPayments` | `CustomerId`, `Amount`, `Method`, `Reference`, `ReceivedBy`, `At`, `IdempotencyKey` |

### 3.8 Finance

| Table | Purpose and key columns |
| --- | --- |
| `Cashboxes` | `Code` unique, `Name`, `WarehouseId`, `Type` (Drawer, Safe, Bank), `CurrentBalance`, `IsActive` |
| `CashierSessions` | `Number`, `TerminalId`, `CashierUserId`, `CashboxId`, `OpenedAt`, `OpeningCash`, `ClosedAt`, `ExpectedCash`, `CountedCash`, `Variance`, `VarianceReason`, `ClosedByUserId`, `Status`. Filtered unique index: one Open session per terminal |
| `CashMovements` | `SessionId` nullable, `CashboxId`, `Type` (Sale, Refund, Expense, Withdrawal, Deposit, Transfer, Opening), `Amount` signed, `Method`, `ReferenceType`, `ReferenceId`, `UserId`, `At`, `Note` |
| `Expenses` | `Number`, `CategoryId`, `WarehouseId`, `Amount`, `TaxAmount`, `PaidFromCashboxId`, `SupplierId` nullable, `Description`, `SpentBy`, `SpentAt`, `Status` |
| `ExpenseCategories` | `Name`, `GlAccountCode` |
| `Accounts` | Fixed chart: `Code` unique, `NameAr`, `NameEn`, `Type` (Asset, Liability, Equity, Revenue, Expense), `ParentCode`, `IsPostable` |
| `JournalEntries` | `Number`, `SourceType` (Sale, SaleReturn, Purchase, PurchaseReturn, Payment, Expense, CashTransfer, StockAdjustment, Opening), `SourceId`, `BusinessDate`, `Description`, `PostedBy`, `PostedAt`, `ReversalOfId` nullable |
| `JournalLines` | `EntryId`, `AccountCode`, `Debit`, `Credit`, `WarehouseId` nullable. Check: exactly one side non-zero; the posting service refuses an unbalanced entry |
| `AccountBalances` | Per (AccountCode, FiscalPeriodId): `Debit`, `Credit`, refreshed on post |

### 3.9 Devices and synchronization

| Table | Purpose and key columns |
| --- | --- |
| `SyncOperations` | `TerminalId`, `Kind`, `PayloadHash`, `Status`, `Attempts`, `LastError`, `At` |
| `ReconciliationConflicts` | `TerminalId`, `InvoiceId`, `ProductId`, `Kind` (StockShort, PriceChanged, UnitChanged, NegativeBalance), `Expected`, `Actual`, `Resolution` (Open, Accepted, Adjusted, Returned), `ResolvedBy`, `ResolvedAt`, `Note` |
| `TerminalHeartbeats` | `TerminalId`, `At`, `AppVersion`, `PendingOutboxCount`, `ShadowMode` |
| `BackupRecords` | `BackupId` public, `Mode`, `Type` (Scheduled, Manual, PreRestore), `Frequency`, `SizeBytes`, `Sha256`, `Status`, `VerificationStatus`, `ErrorMessage`, `ScheduledSlot` unique, `CreatedBy`, `CreatedAt` |
| `BackupDestinations` | `Name`, `Kind` (LocalFolder, NetworkFolder, GoogleDrive), `SettingsJson`, `Status`, `LastCheckedAt` |
| `BackupDestinationResults` | `BackupRecordId`, `DestinationId`, `Status`, `RemoteId`, `ErrorMessage` |
| `BackupSettings` | Single row: mode, schedule, time zone, retention numbers, enabled flags |
| `BackupKeys` | `KeyId`, `Source` (Config, App), `Status` (Active, Retired), `CreatedAt`, `RetiredAt`. Key material lives in protected storage, never here |
| `ReportRollups` | `Kind`, `Dimension`, `PeriodStart`, `PeriodEnd`, `PayloadJson`, `RefreshedAt` |
| `OutboxMessages` | `Type`, `PayloadJson`, `Attempts`, `NextAttemptAt`, `ProcessedAt`, `LastError` |
| `Notifications` | `UserId` nullable, `RoleCode` nullable, `Kind`, `TitleAr`, `BodyAr`, `Link`, `ReadAt`, `CreatedAt` |

## 4. Relationships (core)

```mermaid
erDiagram
  Warehouses ||--o{ Terminals : hosts
  Warehouses ||--o{ WarehouseProductBalances : holds
  Products ||--o{ WarehouseProductBalances : stocked_as
  Products ||--o{ ProductUnits : sells_in
  Products ||--o{ ProductBarcodes : identified_by
  Products ||--o{ ProductPrices : priced
  Products ||--o{ ProductBatches : batched
  Products ||--o{ StockMovements : moves
  StockTransfers ||--o{ StockTransferItems : lines
  InventoryCounts ||--o{ InventoryCountItems : lines
  StockAdjustments ||--o{ StockAdjustmentItems : lines
  Terminals ||--o{ SalesInvoices : issues
  CashierSessions ||--o{ SalesInvoices : groups
  SalesInvoices ||--o{ SalesInvoiceItems : lines
  SalesInvoices ||--o{ SalesPayments : paid_by
  SalesInvoices ||--o{ SalesReturns : returned_by
  SalesReturns ||--o{ SalesReturnItems : lines
  Customers ||--o{ SalesInvoices : buys
  Customers ||--o{ CustomerLedgerEntries : owes
  Suppliers ||--o{ PurchaseOrders : receives
  PurchaseOrders ||--o{ PurchaseOrderItems : lines
  PurchaseOrders |o--o{ GoodsReceipts : fulfilled_by
  GoodsReceipts ||--o{ GoodsReceiptItems : lines
  Suppliers ||--o{ PurchaseInvoices : bills
  Suppliers ||--o{ SupplierLedgerEntries : owed
  Cashboxes ||--o{ CashMovements : moves
  CashierSessions ||--o{ CashMovements : contains
  JournalEntries ||--o{ JournalLines : has
  SalesInvoices |o--o| JournalEntries : posts
  Terminals ||--o{ TerminalStockReservations : leases
  Terminals ||--o{ ReconciliationConflicts : reports
```

## 5. Indexes and constraints that carry weight

| Index or constraint | Why |
| --- | --- |
| `ProductBarcodes.Value` unique | Two products can never answer one scan |
| `Products.Sku` unique | Stable external reference |
| `WarehouseProductBalances (WarehouseId, ProductId)` unique | One balance per pair |
| `SalesInvoices.Number` unique, `(TerminalId, IdempotencyKey)` unique | No duplicate invoice from a retry |
| `SalesInvoices (BusinessDate, WarehouseId)` | Daily reports and dashboards |
| `SalesInvoiceItems (ProductId, InvoiceId)` | Product reports and drill-down |
| `StockMovements (WarehouseId, ProductId, CreatedAt)` and `(ReferenceType, ReferenceId)` | Ledger history and document drill-down |
| `CashierSessions` filtered unique on `TerminalId` where status is Open | One open session per terminal |
| `CustomerLedgerEntries (CustomerId, At)` | Statements |
| `JournalLines (AccountCode, EntryId)` | Trial balance and profit and loss |
| `AuditLogs (CreatedAt)`, `(EntityType, EntityId)` | Audit search and entity history |
| `BackupRecords.ScheduledSlot` unique | One backup per scheduled slot |
| `TerminalStockReservations (TerminalId, WarehouseId, ProductId)` unique | Reservation maths stays simple |
| Check `WarehouseProductBalances.Quantity >= 0` (disabled only when settings allow negative) | Oversell refused by the database too |
| Check `SalesInvoiceItems.Quantity > 0` and `LineTotal >= 0` | A negative sale is a return document, not a line |
| Check `JournalLines` exactly one side non-zero | No two-sided or zero lines |

## 6. Immutability and reversal rules

| Table | Allowed operations |
| --- | --- |
| `SalesInvoices` | Insert; status change only. Amounts never change |
| `SalesInvoiceItems`, `SalesPayments` | Insert only. A wrong payment is a reversal payment row |
| `SalesReturns`, `SalesReturnItems` | Insert only |
| `StockMovements` | Insert only; no delete path in the API |
| `JournalEntries`, `JournalLines` | Insert only; a correction is a reversal entry referencing the original |
| `AuditLogs` | Insert only; purge only through the retention job, which writes its own audit row |
| `Products`, `Customers`, `Suppliers`, `Users`, `Warehouses` | Update allowed with `rowversion`; delete means `IsDeleted = 1` |

## 7. Numbering

| Document | Format | Allocation |
| --- | --- | --- |
| Sales invoice, online | `{terminalCode}-{yyyyMM}-{seq:6}` | `DocumentSequence` row per terminal and month, locked and incremented inside the sale transaction |
| Sales invoice, shadow mode | Same format from the terminal's granted range | The server grants each terminal a range of 10,000 numbers per month; the terminal cannot exceed it |
| Sales return | `RET-{yyyyMM}-{seq:6}` | Per business |
| Purchase order, receipt, invoice, return | `PO-`, `GR-`, `PI-`, `PR-` plus year and sequence | Per business |
| Transfer, count, adjustment | `TR-`, `CNT-`, `ADJ-` plus year and sequence | Per business |
| Journal entry | `JE-{year}-{seq:6}` | Per business and year |

Gaps are allowed. Reuse is not: a sequence row is never decremented.

## 8. Seed data

Seeded by migration or first-run, never by a demo script in production:

- nine roles with their default permissions, and the permission registry with Arabic labels;
- the chart of accounts (a fixed list of about 40 accounts);
- tax categories (`Standard 14%`, `Zero`, `Exempt`) with the rate editable by the owner;
- units (Piece, Box, Carton, Dozen, Kilogram, Gram, Liter, Bottle, Pack);
- customer types;
- one warehouse (`MAIN`), one cashbox and one terminal record created by the first-run flow;
- the `BusinessSettings` row with EGP, the default tax rate, negative stock off and shadow mode off.

No sample products and no sample sales. Demo rows in a live database are hard to tell apart from real ones.

## 9. Growth, retention and the 10 GB question

Volume estimate at the design target (2,000 invoices a day, 8 lines each):

| Table | Rows per year | Approx bytes per row | Per year |
| --- | --- | --- | --- |
| `SalesInvoices` | 730,000 | 400 | 0.3 GB |
| `SalesInvoiceItems` | 5,800,000 | 250 | 1.5 GB |
| `StockMovements` | 6,000,000 | 200 | 1.2 GB |
| `AuditLogs` | 2,000,000 | 600 | 1.2 GB |
| `JournalLines` | 3,000,000 | 150 | 0.5 GB |
| Indexes | | | about 1.0 GB |
| **Total** | | | **about 6 GB a year** |

That is the honest number, and it means **SQL Server Express (10 GB per database) fills in under two years at this volume**. Three options, and the owner picks one (D-1):

1. **SQL Server Express with an archive policy from day one.** A yearly archive database holds closed fiscal years read-only; the live database keeps the current and previous year; reports over older years read the archive through the same reporting layer. Licence cost zero, about 3 days of build.
2. **SQL Server Standard on the shop server.** No cap, but a licence cost the owner has said he wants to avoid.
3. **PostgreSQL 17.** No cap, no licence, mature backup and point-in-time recovery, and a solid EF Core provider. It breaks the one-engine rule and depends on host support for the demo site.

Decided by the owner on 2026-12-08: **option 1, SQL Server Express with a yearly archive database.** The archive job, the read-only archive reporting path and the size monitor are part of Phase 5. Options 2 and 3 stay documented in case the shop outgrows the archive model; the schema is portable because it uses no SQL Server specific type except `rowversion`, which maps to `xmin` in PostgreSQL.

## 10. Migration and test strategy

- EF Core migrations only, one per slice, named after the slice, generated with `dotnet ef` and reviewed by hand before commit.
- Every migration must run on both SQL Server and SQLite, because integration tests run on SQLite. Provider-specific constructs are guarded by provider checks in the configuration.
- A migration that touches a table with data ships with a test that runs it against a seeded database and asserts the data survives.
- The demo deployment creates the schema by migration on first start, with no manual SQL.

## 11. What this design deliberately does not do

- No `CompanyId`, no tenant filter, no per-company backup.
- No invoice-line tax breakdown table until a market needs several rates per line; Egyptian VAT is one rate per line today, and the tax adapter builds the breakdown at submission.
- No event sourcing. The append-only movement and journal tables give the same audit value for a fraction of the complexity.
- No soft delete on documents, so a report can never silently miss a row.
- No rounding helper scattered through the code: one `Money` value object in the Domain owns rounding, and the database stores what it produced.

## 12. Tables added in revision R1

Added after independent review. Every table keeps the conventions of sections 1 and 2: PascalCase, integer identity keys, `rowversion` on mutable rows, `CreatedAt`/`CreatedBy`, no soft delete except where stated.

### 12.1 ScaleBarcodeFormats

| Column | Type | Notes |
| --- | --- | --- |
| Id | int PK | |
| StoreId | int FK | Scales differ per store, and one store may run two brands |
| Name | nvarchar(80) | Arabic label of the format, for the settings screen |
| Prefix | nvarchar(4) | Routing key, indexed. Checked before the unique barcode lookup |
| PluLength | int | Digits that make up the product code |
| WeightDigits | int | Digits carrying the weight or price, 0 when absent |
| PriceDigits | int | Digits carrying the label price, 0 when absent |
| WeightDivisor | int | 1000 for grams, 100 for a two-decimal format |
| CheckDigitRule | nvarchar(20) | `none`, `ean13`, `mod10` |
| IsEnabled | bit | |
| SampleVerifiedAt | datetimeoffset NULL | Set only when a real sample label validated the format |

Index: unique `(StoreId, Prefix)`.

### 12.2 SupplierProducts

| Column | Type | Notes |
| --- | --- | --- |
| Id | int PK | |
| SupplierId | int FK | |
| ProductId | int FK | |
| SupplierItemCode | nvarchar(60) | Their code, indexed |
| SupplierBarcode | nvarchar(60) NULL | The case barcode on the carton, indexed, unique per supplier |
| PackSize | decimal(18,4) | How many base units their case holds |
| LastPrice | decimal(18,4) NULL | Last purchase price, for comparison only |

Index: unique `(SupplierId, SupplierItemCode)`; index `(SupplierId, SupplierBarcode)` filtered where the barcode is not null. Without this table every invoice line is a manual lookup and a case barcode cannot be scanned.

### 12.3 ReasonCodes

`Id`, `Code` (nvarchar 30, unique), `LabelAr`, `Area` (override, discount, refund, no-sale, receiving), `IsActive`. Seeded with a starter list; the owner can add codes but cannot delete one that is referenced.

### 12.4 OversightEntries

`Id`, `BusinessDate`, `CashierUserId`, `Kind` (post-sale void, no-receipt refund, price override, discount, no-sale open, session variance), `DocumentType`, `DocumentId`, `Amount`, `ReasonCodeId NULL`, `ApprovedByUserId NULL`, `CreatedAt`. Index `(BusinessDate, CashierUserId)` and `(Kind, BusinessDate)`. Append-only: no update or delete path in the API, and the row participates in the audit chain.

### 12.5 SalesReturnPayments

Mirrors `SalesPayments`: `Id`, `SalesReturnId`, `Method` (cash, card, credit, store credit), `Amount`, `Reference NULL`, `CreatedAt`. Together the rows must equal the return total, asserted by a constraint-level check in the service and a test.

### 12.6 Stock count snapshot and movements

`StockCounts` gains `SnapshotAt` and `FreezeWarehouse bit`. Two new tables carry the replay: `StockCountSnapshotLines` (count id, product, batch, warehouse, quantity at snapshot) and `StockCountMovements` (count id, movement reference, product, batch, signed quantity, occurred at). The variance is counted quantity minus (snapshot plus movements after the snapshot), computed per line and stored with the count when it is approved. Only counted lines produce an adjustment.

### 12.7 Columns added to existing tables

| Table | Column | Why |
| --- | --- | --- |
| Products | `TaxCategoryId` | Tax per product category, so a schedule-taxed good carries its own rate |
| Products | `TareWeightGrams` | Packaging weight for weighed goods |
| Products | `SearchNameNormalized` | Arabic-normalized name (alef, yeh, teh marbuta, diacritics, tatweel removed) |
| Products | `SearchCodeNormalized` | Normalized SKU and barcode text for the same search |
| InvoiceLines, SalesReturnLines | `BusinessDate` | Denormalized so reporting never joins for the day |
| InvoiceLines, SalesReturnLines | `WarehouseId` | Denormalized for the same reason |
| InvoiceLines | `ScaleFormatId NULL`, `GrossWeightGrams`, `TareWeightGrams`, `LabelPrice` | A weighed line records how it was read and what the label claimed |
| CashSessions | `RecoveredByUserId NULL`, `RecoveredAt NULL`, `IsRecovered` | The crashed-terminal rule |
| Batches | `MarkdownPercent NULL`, `MarkdownFrom NULL` | Near-expiry markdown |

### 12.8 Indexes that carry the measured paths

| Index | Serves |
| --- | --- |
| `ProductBarcodes (Value)` unique | Ordinary scan resolve, single-row seek |
| `Products (SearchNameNormalized)` and a full-text index on the same column | Typed Arabic search on the POS and the dashboard |
| `SupplierProducts (SupplierId, SupplierBarcode)` | Case barcode at receiving |
| `InvoiceLines (BusinessDate, WarehouseId, ProductId)` | Daily sales and margin reports without a join to the invoice header |
| `OversightEntries (BusinessDate, CashierUserId)` | The per-cashier oversight report |

The barcode path is a prefix check against the small `ScaleBarcodeFormats` table followed, for ordinary labels, by one unique seek. That is the path measured in Phase 4 and reported with hardware and dataset size, not asserted.
