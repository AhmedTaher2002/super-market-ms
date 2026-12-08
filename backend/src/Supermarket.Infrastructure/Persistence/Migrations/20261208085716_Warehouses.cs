using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Supermarket.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Warehouses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockOnHands_ProductId",
                table: "StockOnHands");

            migrationBuilder.AddColumn<int>(
                name: "WarehouseId",
                table: "StockOnHands",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "WarehouseId",
                table: "StockMovements",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "Warehouses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Warehouses", x => x.Id);
                });

            // One default warehouse, created with the schema, and every existing balance and movement moved into it.
            // His numbers therefore mean exactly what they meant yesterday; nothing is recalculated or dropped.
            migrationBuilder.Sql(
                "INSERT INTO Warehouses (Code, Name, IsDefault, IsActive, CreatedAt) " +
                "VALUES ('MAIN', N'\u0627\u0644\u0645\u062e\u0632\u0646 \u0627\u0644\u0631\u0626\u064a\u0633\u064a', 1, 1, '2026-12-08T00:00:00+00:00');");

            migrationBuilder.Sql(
                "UPDATE StockOnHands SET WarehouseId = (SELECT MIN(Id) FROM Warehouses WHERE IsDefault = 1) WHERE WarehouseId = 0;");

            migrationBuilder.Sql(
                "UPDATE StockMovements SET WarehouseId = (SELECT MIN(Id) FROM Warehouses WHERE IsDefault = 1) WHERE WarehouseId = 0;");

            migrationBuilder.CreateIndex(
                name: "IX_StockOnHands_ProductId_WarehouseId",
                table: "StockOnHands",
                columns: new[] { "ProductId", "WarehouseId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Warehouses_Code",
                table: "Warehouses",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Warehouses_IsDefault",
                table: "Warehouses",
                column: "IsDefault");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Warehouses");

            migrationBuilder.DropIndex(
                name: "IX_StockOnHands_ProductId_WarehouseId",
                table: "StockOnHands");

            migrationBuilder.DropColumn(
                name: "WarehouseId",
                table: "StockOnHands");

            migrationBuilder.DropColumn(
                name: "WarehouseId",
                table: "StockMovements");

            migrationBuilder.CreateIndex(
                name: "IX_StockOnHands_ProductId",
                table: "StockOnHands",
                column: "ProductId",
                unique: true);
        }
    }
}
