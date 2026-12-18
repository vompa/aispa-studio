using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AispaStudio.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261213170045_BusinessLogo : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "BusinessLogos",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: true),
                ContentType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Original = table.Column<byte[]>(type: "bytea", nullable: false),
                Color = table.Column<byte[]>(type: "bytea", nullable: false),
                Grayscale = table.Column<byte[]>(type: "bytea", nullable: false),
                Mono384 = table.Column<byte[]>(type: "bytea", nullable: false),
                Mono576 = table.Column<byte[]>(type: "bytea", nullable: false),
                Width = table.Column<int>(type: "integer", nullable: false),
                Height = table.Column<int>(type: "integer", nullable: false),
                Version = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BusinessLogos", x => x.Id);
                table.ForeignKey(
                    name: "FK_BusinessLogos_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_BusinessLogos_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_BusinessLogos_LocationId",
            schema: "aispa",
            table: "BusinessLogos",
            column: "LocationId");

        migrationBuilder.CreateIndex(
            name: "IX_BusinessLogos_TenantId",
            schema: "aispa",
            table: "BusinessLogos",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_BusinessLogos_TenantId_LocationId",
            schema: "aispa",
            table: "BusinessLogos",
            columns: new[] { "TenantId", "LocationId" },
            unique: true)
            .Annotation("Npgsql:NullsDistinct", false);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "BusinessLogos",
            schema: "aispa");
    }
}
