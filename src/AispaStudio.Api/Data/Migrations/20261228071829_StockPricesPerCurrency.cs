using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AispaStudio.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261228071829_StockPricesPerCurrency : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<decimal>(
            name: "UnitCost",
            schema: "aispa",
            table: "StockMovements",
            type: "numeric(12,4)",
            precision: 12,
            scale: 4,
            nullable: true,
            oldClrType: typeof(decimal),
            oldType: "numeric(12,4)",
            oldPrecision: 12,
            oldScale: 4);

        migrationBuilder.AddColumn<string>(
            name: "Currency",
            schema: "aispa",
            table: "PurchaseOrders",
            type: "character varying(3)",
            maxLength: 3,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AlterColumn<decimal>(
            name: "UnitCost",
            schema: "aispa",
            table: "PurchaseOrderLines",
            type: "numeric(12,4)",
            precision: 12,
            scale: 4,
            nullable: true,
            oldClrType: typeof(decimal),
            oldType: "numeric(12,4)",
            oldPrecision: 12,
            oldScale: 4);

        migrationBuilder.CreateTable(
            name: "StockItemPrices",
            schema: "aispa",
            columns: table => new
            {
                ItemId = table.Column<Guid>(type: "uuid", nullable: false),
                Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                UnitCost = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StockItemPrices", x => new { x.ItemId, x.Currency });
                table.ForeignKey(
                    name: "FK_StockItemPrices_StockItems_ItemId",
                    column: x => x.ItemId,
                    principalSchema: "aispa",
                    principalTable: "StockItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_StockItemPrices_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_StockItemPrices_TenantId",
            schema: "aispa",
            table: "StockItemPrices",
            column: "TenantId");

        // Übernommen wird ein Preis über 0 nur, wenn alle Standorte eines Spas dieselbe Währung haben. Sonst ist der alte Wert ein über
        // mehrere Währungen gemittelter Mischpreis und bleibt unbekannt.
        migrationBuilder.Sql("""
            INSERT INTO aispa."StockItemPrices" ("ItemId", "Currency", "UnitCost", "TenantId")
            SELECT i."Id", s."Currency", i."UnitCost", i."TenantId"
            FROM aispa."StockItems" i
            JOIN (SELECT "TenantId", min("Currency") AS "Currency" FROM aispa."Locations" GROUP BY "TenantId" HAVING count(DISTINCT "Currency") = 1) s
              ON s."TenantId" = i."TenantId"
            WHERE i."UnitCost" > 0;
            """);
        // Eine 0 in einer Bestellposition hieß bisher auch „unbekannt“; eine Lieferung darf sie nicht als kostenlos mitteln. Lagerbewegungen
        // werden nur angefügt und bleiben, wie sie sind.
        migrationBuilder.Sql("""UPDATE aispa."PurchaseOrderLines" SET "UnitCost" = NULL WHERE "UnitCost" = 0;""");

        // Bestellungen merken sich ihre Währung: bisher galt die des Standorts. Hat das Spa mehrere Währungen, kann der Preis einer offenen
        // Position aus einer anderen stammen (Mischpreis am Material) und gilt nicht mehr.
        migrationBuilder.Sql("""
            UPDATE aispa."PurchaseOrders" o SET "Currency" = l."Currency" FROM aispa."Locations" l WHERE l."Id" = o."LocationId";
            UPDATE aispa."PurchaseOrderLines" p SET "UnitCost" = NULL
            FROM aispa."PurchaseOrders" o
            WHERE o."Id" = p."OrderId" AND o."Status" IN ('Draft', 'Ordered', 'PartiallyReceived')
              AND o."TenantId" IN (SELECT "TenantId" FROM aispa."Locations" GROUP BY "TenantId" HAVING count(DISTINCT "Currency") > 1);
            """);

        migrationBuilder.DropColumn(
            name: "UnitCost",
            schema: "aispa",
            table: "StockItems");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "UnitCost",
            schema: "aispa",
            table: "StockItems",
            type: "numeric(12,4)",
            precision: 12,
            scale: 4,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.Sql("""
            UPDATE aispa."StockItems" i SET "UnitCost" = p."UnitCost"
            FROM aispa."StockItemPrices" p
            JOIN (SELECT "TenantId", min("Currency") AS "Currency" FROM aispa."Locations" GROUP BY "TenantId" HAVING count(DISTINCT "Currency") = 1) s
              ON s."TenantId" = p."TenantId" AND s."Currency" = p."Currency"
            WHERE p."ItemId" = i."Id";
            UPDATE aispa."StockMovements" SET "UnitCost" = 0 WHERE "UnitCost" IS NULL;
            UPDATE aispa."PurchaseOrderLines" SET "UnitCost" = 0 WHERE "UnitCost" IS NULL;
            """);

        migrationBuilder.DropColumn(
            name: "Currency",
            schema: "aispa",
            table: "PurchaseOrders");

        migrationBuilder.AlterColumn<decimal>(
            name: "UnitCost",
            schema: "aispa",
            table: "StockMovements",
            type: "numeric(12,4)",
            precision: 12,
            scale: 4,
            nullable: false,
            defaultValue: 0m,
            oldClrType: typeof(decimal),
            oldType: "numeric(12,4)",
            oldPrecision: 12,
            oldScale: 4,
            oldNullable: true);

        migrationBuilder.AlterColumn<decimal>(
            name: "UnitCost",
            schema: "aispa",
            table: "PurchaseOrderLines",
            type: "numeric(12,4)",
            precision: 12,
            scale: 4,
            nullable: false,
            defaultValue: 0m,
            oldClrType: typeof(decimal),
            oldType: "numeric(12,4)",
            oldPrecision: 12,
            oldScale: 4,
            oldNullable: true);

        migrationBuilder.DropTable(
            name: "StockItemPrices",
            schema: "aispa");
    }
}
