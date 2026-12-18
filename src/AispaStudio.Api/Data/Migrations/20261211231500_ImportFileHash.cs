using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AispaStudio.Api.Data.Migrations
{

    /// <inheritdoc />
    public partial class ImportFileHash : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FileHash",
                schema: "aispa",
                table: "Imports",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Imports_Kind_FileHash",
                schema: "aispa",
                table: "Imports",
                columns: new[] { "Kind", "FileHash" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Imports_Kind_FileHash",
                schema: "aispa",
                table: "Imports");

            migrationBuilder.DropColumn(
                name: "FileHash",
                schema: "aispa",
                table: "Imports");
        }
    }
}
