using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AispaStudio.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261228183515_RegisterFiscalId : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_CashRegisters_TenantId_Code",
            schema: "aispa",
            table: "CashRegisters");

        migrationBuilder.AddColumn<string>(
            name: "FiscalId",
            schema: "aispa",
            table: "CashRegisters",
            type: "character varying(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "");

        // Ältere Kassen behalten ihre bisherige Kassen-ID, an ihr hängt die Signaturkette. Als Typwechsel statt UPDATE: Der Abgleich und das Protokoll halten das nicht für eine Änderung.
        migrationBuilder.Sql("""
            ALTER TABLE aispa."CashRegisters" ALTER COLUMN "FiscalId" DROP DEFAULT,
                ALTER COLUMN "FiscalId" TYPE character varying(50) USING "Code";
            """);

        migrationBuilder.CreateIndex(
            name: "IX_CashRegisters_TenantId_FiscalId",
            schema: "aispa",
            table: "CashRegisters",
            columns: new[] { "TenantId", "FiscalId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Mit der Spalte ginge die Kassen-ID verloren, mit der die Belege neuer Kassen signiert und ihre Umsatzzähler verschlüsselt sind.
        migrationBuilder.Sql("""
            DO $$ BEGIN
                IF EXISTS (SELECT 1 FROM aispa."CashRegisters" WHERE "FiscalId" <> "Code") THEN
                    RAISE EXCEPTION 'Zurückrollen nicht möglich: Es gibt Kassen mit eigener Kassen-ID, ihre Belegkette hängt daran.';
                END IF;
            END $$;
            """);

        migrationBuilder.DropIndex(
            name: "IX_CashRegisters_TenantId_FiscalId",
            schema: "aispa",
            table: "CashRegisters");

        migrationBuilder.DropColumn(
            name: "FiscalId",
            schema: "aispa",
            table: "CashRegisters");

        migrationBuilder.CreateIndex(
            name: "IX_CashRegisters_TenantId_Code",
            schema: "aispa",
            table: "CashRegisters",
            columns: new[] { "TenantId", "Code" },
            unique: true);
    }
}
