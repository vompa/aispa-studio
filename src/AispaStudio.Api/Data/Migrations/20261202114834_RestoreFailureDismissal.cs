using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AispaStudio.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class RestoreFailureDismissal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RestoreFailures_AppointmentId",
                schema: "aispa",
                table: "RestoreFailures");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DismissedAt",
                schema: "aispa",
                table: "RestoreFailures",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DismissedByName",
                schema: "aispa",
                table: "RestoreFailures",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DismissedByUserId",
                schema: "aispa",
                table: "RestoreFailures",
                type: "character varying(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_RestoreFailures_AppointmentId",
                schema: "aispa",
                table: "RestoreFailures",
                column: "AppointmentId",
                unique: true,
                filter: "\"DismissedAt\" IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Ohne die Spalten wäre ein Vermerk wieder ein offener Fall, und neben einem offenen Fall scheiterte der eindeutige Index: die Vermerke gehen beim Zurückrollen verloren.
            migrationBuilder.Sql("DELETE FROM aispa.\"RestoreFailures\" WHERE \"DismissedAt\" IS NOT NULL;");

            migrationBuilder.DropIndex(
                name: "IX_RestoreFailures_AppointmentId",
                schema: "aispa",
                table: "RestoreFailures");

            migrationBuilder.DropColumn(
                name: "DismissedAt",
                schema: "aispa",
                table: "RestoreFailures");

            migrationBuilder.DropColumn(
                name: "DismissedByName",
                schema: "aispa",
                table: "RestoreFailures");

            migrationBuilder.DropColumn(
                name: "DismissedByUserId",
                schema: "aispa",
                table: "RestoreFailures");

            migrationBuilder.CreateIndex(
                name: "IX_RestoreFailures_AppointmentId",
                schema: "aispa",
                table: "RestoreFailures",
                column: "AppointmentId",
                unique: true);
        }
    }
}
