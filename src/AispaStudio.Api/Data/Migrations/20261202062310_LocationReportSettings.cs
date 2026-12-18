using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AispaStudio.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class LocationReportSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LocationReportSettings",
                schema: "aispa",
                columns: table => new
                {
                    LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    NoShowRatePercent = table.Column<int>(type: "integer", nullable: false),
                    CancellationRatePercent = table.Column<int>(type: "integer", nullable: false),
                    StaffUtilizationFloorPercent = table.Column<int>(type: "integer", nullable: false),
                    StaffUtilizationCeilingPercent = table.Column<int>(type: "integer", nullable: false),
                    RoomUtilizationFloorPercent = table.Column<int>(type: "integer", nullable: false),
                    MarginRateFloorPercent = table.Column<int>(type: "integer", nullable: false),
                    MarginDropPoints = table.Column<int>(type: "integer", nullable: false),
                    RevenueDropPercent = table.Column<int>(type: "integer", nullable: false),
                    EmployeeGapPoints = table.Column<int>(type: "integer", nullable: false),
                    EmployeeMinShiftHours = table.Column<int>(type: "integer", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LocationReportSettings", x => x.LocationId);
                    table.ForeignKey(
                        name: "FK_LocationReportSettings_Locations_LocationId",
                        column: x => x.LocationId,
                        principalSchema: "aispa",
                        principalTable: "Locations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LocationReportSettings_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "aispa",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LocationReportSettings_TenantId",
                schema: "aispa",
                table: "LocationReportSettings",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LocationReportSettings",
                schema: "aispa");
        }
    }
}
