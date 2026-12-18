using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AispaStudio.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261215035509_AiKeyProvider : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Provider",
            schema: "aispa",
            table: "ClaudeKeySetting",
            type: "character varying(32)",
            maxLength: 32,
            nullable: false,
            defaultValue: "Anthropic");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Provider",
            schema: "aispa",
            table: "ClaudeKeySetting");
    }
}
