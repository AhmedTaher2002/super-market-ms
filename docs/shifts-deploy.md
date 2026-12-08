# Deploying tills and shifts

Branch `shifts-wip`. Nothing here has run against the live database yet: two attempts failed at startup and were
rolled back whole, and the database was verified afterwards to be untouched (no `Tills`, no `Shifts`, no
`Sales.TillId`, no `Sales.ShiftId`, no history row).

## The exact DDL this migration runs

Migration `20261208102046_TillsAndShifts`, generated for SQL Server with `dotnet ef migrations script`:

```sql
﻿BEGIN TRANSACTION;
ALTER TABLE [Sales] ADD [ShiftId] int NULL;

ALTER TABLE [Sales] ADD [TillId] int NULL;

CREATE TABLE [Tills] (
    [Id] int NOT NULL IDENTITY,
    [Code] nvarchar(450) NOT NULL,
    [Name] nvarchar(max) NOT NULL,
    [WarehouseId] int NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(max) NULL,
    CONSTRAINT [PK_Tills] PRIMARY KEY ([Id])
);

CREATE TABLE [Shifts] (
    [Id] int NOT NULL IDENTITY,
    [TillId] int NOT NULL,
    [OpenedBy] nvarchar(max) NOT NULL,
    [OpenedAt] datetimeoffset NOT NULL,
    [OpenedAtUnix] bigint NOT NULL,
    [OpeningFloat] decimal(18,4) NOT NULL,
    [ClosedBy] nvarchar(max) NULL,
    [ClosedAt] datetimeoffset NULL,
    [CountedCash] decimal(18,4) NULL,
    [ExpectedCash] decimal(18,4) NULL,
    [Difference] decimal(18,4) NULL,
    [Note] nvarchar(max) NULL,
    [Status] nvarchar(450) NOT NULL,
    CONSTRAINT [PK_Shifts] PRIMARY KEY ([Id])
);

CREATE INDEX [IX_Shifts_OpenedAtUnix] ON [Shifts] ([OpenedAtUnix]);

CREATE INDEX [IX_Shifts_TillId_Status] ON [Shifts] ([TillId], [Status]);

CREATE UNIQUE INDEX [IX_Tills_Code] ON [Tills] ([Code]);

CREATE INDEX [IX_Tills_IsActive] ON [Tills] ([IsActive]);

ALTER TABLE [Tills] ADD CONSTRAINT [FK_Tills_Warehouses_WarehouseId] FOREIGN KEY ([WarehouseId]) REFERENCES [Warehouses] ([Id]) ON DELETE NO ACTION;

ALTER TABLE [Shifts] ADD CONSTRAINT [FK_Shifts_Tills_TillId] FOREIGN KEY ([TillId]) REFERENCES [Tills] ([Id]) ON DELETE NO ACTION;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261208102046_TillsAndShifts', N'10.0.15');

COMMIT;
GO
```

Two foreign keys come with it, both `ON DELETE NO ACTION`: `Shifts.TillId -> Tills.Id` (a till with shifts cannot be
deleted) and `Tills.WarehouseId -> Warehouses.Id` (nullable: a till may be pinned to no warehouse, but a warehouse a
till points at cannot be deleted).

The widest index key here is `[TillId], [Status]` = 4 + 900 bytes, well inside the 1,700-byte limit on this server
(SQL Server 2025 Express, 17.0.5065.9).

## What was wrong with the first two attempts

1. The migration EF scaffolded by default used the **SQLite provider** and came out with `INTEGER` column types and
   231 `AlterColumn` statements of snapshot drift. It cannot apply on SQL Server.
2. The drift came from the model snapshot being stale: it described the schema as SQLite types. Every column it wanted
   to "fix" is in fact already correct in the live database - `Products.BasePrice decimal(18,4)`,
   `Products.Name nvarchar(max)`, `Sales`/`SaleLines` decimals `(18,4)`, `Users.Username nvarchar(450)`,
   `Warehouses.Code nvarchar(450)`, `Warehouses.Name nvarchar(max)`. Checked read-only against the live database.
3. The snapshot has been regenerated against the SQL Server provider and the throwaway migration deleted, so
   `dotnet ef migrations has-pending-model-changes` now reports no changes and the next migration will be clean.
   The DDL above is unchanged by that.
4. Why the second, drift-free attempt still failed at startup is **not known**. stdout logging was off at the time, so
   nothing was written. It is on now, so the next attempt leaves a log at `/wwwroot/logs/stdout_<timestamp>.log`.

## Deploy steps (one clean run, when he is not selling)

1. Pre-check, read-only, on the live database:
   ```sql
   SELECT (SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME IN ('Tills','Shifts')) AS tables_left,
          (SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME='Sales' AND COLUMN_NAME IN ('TillId','ShiftId')) AS sales_cols,
          (SELECT COUNT(*) FROM __EFMigrationsHistory WHERE MigrationId LIKE '%TillsAndShifts%') AS history_rows;
   ```
   All three must be 0. If any is not, stop and report before writing anything.
2. Publish: `dotnet publish -c Release -o /tmp/pubcost` from `backend/src/Supermarket.Api` after syncing the frontend
   build into `wwwroot` (the publish copies `wwwroot`, it does not build the frontend).
3. Upload `app_offline.htm`, wait, upload the four `Supermarket*.dll` files and verify each remote size against local.
   Then download the host's own `appsettings.Production.json`, flip `Database:AutoMigrate` to `true` in that downloaded
   file, and upload it. Never upload a config file from the publish output - see `deploy-discipline.md`.
4. Remove `app_offline.htm` and poll `https://supermarket-ms.runasp.net/health/ready` until it reads
   `{"status":"ready","applied":9,"pending":[]}`.
5. If it does not come up within a minute: fetch the newest `/wwwroot/logs/stdout_*.log` over FTP and read the
   exception. Do not retry blind.
6. Download the host's `appsettings.Production.json` again, set `AutoMigrate` back to `false` in that file, upload it,
   recycle, and read `/health/ready` again: `ready`, `applied 9`, `pending []`.
7. Verify in the app: `/shifts` lists the tills (none yet), creating a till works, opening a shift with a float works,
   and the POS till selector shows it. Do not create data in his shop beyond one till he can delete, and only with his
   agreement.
8. Rollback, if anything looks wrong: publish `f7d87cd` from a clean worktree and upload those four DLLs with the same
   offline-page procedure. That is exactly what the site runs today.

## What the feature does

- A till is a drawer, not a branch and not its own inventory: several tills share the shop's stock, and a till may be
  pinned to a warehouse.
- A shift belongs to a till. One open shift per till at a time; opening a second one is refused with the name of
  whoever holds it and since when.
- A shift opens with the float in the drawer and closes with the counted figure. Expected = float + the cash sales
  rung on that till during the shift; the difference is stored on the shift, never swallowed.
- A shift left open overnight stays open and shows as open. Nothing rolls it over.
- A sale that names a till is stamped with the till and with the open shift on it. A till with no open shift still
  sells: the sale is stamped with the till and counted in no drawer, which is visible rather than blocking a sale.

## Local proof (SQLite, throwaway database)

- Till created, shift opened with 200, cash sale of 50 rung on it: `/tills` showed `cashSales 50`, `expectedNow 250`.
- Closing with counted 250: `difference 0`. Closing with counted 195 on another shift: `difference -5`, note kept.
- Second open on the same till: 409. Second close of the same shift: 409.
- A sale with no `tillId` still succeeds and is counted in no drawer.
- Fresh install: the startup seeder now creates the default warehouse, so a new shop's first sale works. Before that
  fix it failed with "Sequence contains no elements".
- The screen itself was checked at 1440 and 390 wide: times render in the device's local time (not raw UTC), the
  bidi-safe spans keep the date from being scrambled inside Arabic text, and the action inputs and buttons wrap
  instead of being clipped on a phone.
