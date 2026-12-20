using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StockFlow.Inventory.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RecordWhoMovedStock : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Rows written before this migration get an empty user ID, which UserId refuses to
            // load. No database had such rows when this was written; one that does must set them
            // to a real user first.
            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                schema: "inventory",
                table: "StockTransfers",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "PerformedBy",
                schema: "inventory",
                table: "InventoryMovements",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CreatedBy",
                schema: "inventory",
                table: "StockTransfers");

            migrationBuilder.DropColumn(
                name: "PerformedBy",
                schema: "inventory",
                table: "InventoryMovements");
        }
    }
}
