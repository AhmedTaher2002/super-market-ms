# Warehouses: design before code

Current state: there is no warehouse anywhere in the model. `StockOnHand` is one row per product
(`ProductId`, `Quantity`, `LastCost`), `StockMovement` explains every change to that single number, and the POS,
stock-in and the reports all read the same row. So "add warehouses" is a change to the shape of stock, not a new screen.

## Model

`Warehouse`
- `Id`, `Code`, `Name`, `IsDefault`, `IsActive`, `CreatedAt`, `CreatedBy`
- Exactly one row has `IsDefault = true`. Migration seeds `المخزن الرئيسي` and makes it the default, so every existing
  quantity keeps the meaning it has today.

`StockOnHand` gains `WarehouseId`
- Unique index becomes `(ProductId, WarehouseId)`.
- Existing rows are moved to the default warehouse, so nothing changes for the user on day one.

`StockMovement` gains `WarehouseId`
- The ledger must stay able to explain a quantity: a balance per warehouse is the sum of that warehouse's movements.

`StockTransfer`
- `Id`, `Number`, `FromWarehouseId`, `ToWarehouseId`, `Status`, `Note`, `CreatedAt`, `CreatedBy`, `ReceivedAt`, `ReceivedBy`
- Lines: `ProductId`, `Quantity`, `QuantityReceived`
- Status: `Draft` → `Sent` → `Received`, or `Cancelled` while draft.

## How stock moves

- **Sale**: decrement the warehouse the sale was rung in (POS picks the default until a cashier is assigned a warehouse).
- **Goods receipt**: into the warehouse chosen on the receipt, not always the default.
- **Adjustment**: per warehouse, with the same reason field it has today.
- **Transfer**: on `Sent`, the source loses the quantity and a movement of kind `TransferOut` is written; on `Received`,
  the destination gains it with `TransferIn`. Nothing is written on `Draft`. The gap between the two is the
  in-transit quantity, and it is visible because each side is its own movement row rather than one balanced pair.

## Screens

- Settings → المستودعات: list, add, set default, deactivate (never delete one that holds stock or movements).
- Stock screen: a warehouse selector next to the search, and the balance shown for that warehouse.
- Transfers: a new screen under المخزون listing transfers with their status, and a form to create one from the
  current balances.
- Reports: stock per warehouse, plus the existing low-stock report scoped by warehouse.

## Permissions already defined

`warehouses.edit`, `transfers.create`, `transfers.approve`, `transfers.ship`, `transfers.receive` exist in
`PermissionCatalog` and are already granted to WarehouseManager / WarehouseEmployee. Nothing new to seed.

## Migration order (one deploy, one boot)

1. Create `Warehouses`, seed the default row.
2. Add `WarehouseId` to `StockOnHands` and `StockMovements`, backfill with the default warehouse id, then swap the
   unique index on `StockOnHands`.
3. Create `StockTransfers` and `StockTransferLines`.

The live database does not run migrations on boot on this host (checked 2026-12-08: AutoMigrate was on in
appsettings and the new column was still absent after a recycle). So the migration is applied through the panel T-SQL
and its row written to `__EFMigrationsHistory`, then verified by reading the table columns back.
