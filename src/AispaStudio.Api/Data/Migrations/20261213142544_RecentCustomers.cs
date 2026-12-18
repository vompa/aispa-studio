using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AispaStudio.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261213142544_RecentCustomers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "RecentCustomers",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                OpenedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RecentCustomers", x => x.Id);
                table.ForeignKey(
                    name: "FK_RecentCustomers_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_RecentCustomers_TenantId",
            schema: "aispa",
            table: "RecentCustomers",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_RecentCustomers_UserId_CustomerId",
            schema: "aispa",
            table: "RecentCustomers",
            columns: new[] { "UserId", "CustomerId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RecentCustomers_UserId_OpenedAt",
            schema: "aispa",
            table: "RecentCustomers",
            columns: new[] { "UserId", "OpenedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "RecentCustomers",
            schema: "aispa");
    }
}
