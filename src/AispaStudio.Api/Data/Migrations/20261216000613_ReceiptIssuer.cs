using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AispaStudio.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261216000613_ReceiptIssuer : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "CompanyLegalName",
            schema: "aispa",
            table: "Receipts",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "CompanyRegisterCourt",
            schema: "aispa",
            table: "Receipts",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "CompanyRegisterNumber",
            schema: "aispa",
            table: "Receipts",
            type: "character varying(30)",
            maxLength: 30,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "CompanyVatId",
            schema: "aispa",
            table: "Receipts",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SpaName",
            schema: "aispa",
            table: "Receipts",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "CompanyLegalName",
            schema: "aispa",
            table: "Receipts");

        migrationBuilder.DropColumn(
            name: "CompanyRegisterCourt",
            schema: "aispa",
            table: "Receipts");

        migrationBuilder.DropColumn(
            name: "CompanyRegisterNumber",
            schema: "aispa",
            table: "Receipts");

        migrationBuilder.DropColumn(
            name: "CompanyVatId",
            schema: "aispa",
            table: "Receipts");

        migrationBuilder.DropColumn(
            name: "SpaName",
            schema: "aispa",
            table: "Receipts");
    }
}
