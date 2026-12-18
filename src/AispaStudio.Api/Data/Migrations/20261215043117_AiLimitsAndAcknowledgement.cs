using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AispaStudio.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261215043117_AiLimitsAndAcknowledgement : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "AcknowledgedAt",
            schema: "aispa",
            table: "InboundMails",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "Automated",
            schema: "aispa",
            table: "InboundMails",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "AiLimitSetting",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                DailyTokenLimit = table.Column<long>(type: "bigint", nullable: false),
                OnlineDailyQuestions = table.Column<int>(type: "integer", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AiLimitSetting", x => x.Id);
                table.ForeignKey(
                    name: "FK_AiLimitSetting_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AiLimitSetting_TenantId",
            schema: "aispa",
            table: "AiLimitSetting",
            column: "TenantId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AiLimitSetting",
            schema: "aispa");

        migrationBuilder.DropColumn(
            name: "AcknowledgedAt",
            schema: "aispa",
            table: "InboundMails");

        migrationBuilder.DropColumn(
            name: "Automated",
            schema: "aispa",
            table: "InboundMails");
    }
}
