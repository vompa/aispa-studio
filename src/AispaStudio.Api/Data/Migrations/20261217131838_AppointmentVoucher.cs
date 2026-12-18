using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AispaStudio.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261217131838_AppointmentVoucher : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "VoucherId",
            schema: "aispa",
            table: "Appointments",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Appointments_VoucherId",
            schema: "aispa",
            table: "Appointments",
            column: "VoucherId");

        migrationBuilder.AddForeignKey(
            name: "FK_Appointments_Vouchers_VoucherId",
            schema: "aispa",
            table: "Appointments",
            column: "VoucherId",
            principalSchema: "aispa",
            principalTable: "Vouchers",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Appointments_Vouchers_VoucherId",
            schema: "aispa",
            table: "Appointments");

        migrationBuilder.DropIndex(
            name: "IX_Appointments_VoucherId",
            schema: "aispa",
            table: "Appointments");

        migrationBuilder.DropColumn(
            name: "VoucherId",
            schema: "aispa",
            table: "Appointments");
    }
}
