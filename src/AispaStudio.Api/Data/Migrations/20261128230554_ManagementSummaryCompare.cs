using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AispaStudio.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class ManagementSummaryCompare : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ManagementSummaries_LocationId_From_Until_Amounts",
                schema: "aispa",
                table: "ManagementSummaries");

            migrationBuilder.AddColumn<string>(
                name: "Compare",
                schema: "aispa",
                table: "ManagementSummaries",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "previous");

            migrationBuilder.CreateIndex(
                name: "IX_ManagementSummaries_LocationId_From_Until_Amounts_Compare",
                schema: "aispa",
                table: "ManagementSummaries",
                columns: new[] { "LocationId", "From", "Until", "Amounts", "Compare" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ManagementSummaries_LocationId_From_Until_Amounts_Compare",
                schema: "aispa",
                table: "ManagementSummaries");

            migrationBuilder.DropColumn(
                name: "Compare",
                schema: "aispa",
                table: "ManagementSummaries");

            migrationBuilder.CreateIndex(
                name: "IX_ManagementSummaries_LocationId_From_Until_Amounts",
                schema: "aispa",
                table: "ManagementSummaries",
                columns: new[] { "LocationId", "From", "Until", "Amounts" },
                unique: true);
        }
    }
}
