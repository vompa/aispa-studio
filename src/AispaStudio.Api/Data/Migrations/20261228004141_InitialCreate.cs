using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace AispaStudio.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261228004141_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "aispa");

        migrationBuilder.EnsureSchema(
            name: "hr");

        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:PostgresExtension:btree_gist", ",,");

        migrationBuilder.CreateTable(
            name: "AspNetRoles",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<string>(type: "text", nullable: false),
                Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                NormalizedName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetRoles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUsers",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<string>(type: "text", nullable: false),
                DisplayName = table.Column<string>(type: "text", nullable: false),
                MustChangePassword = table.Column<bool>(type: "boolean", nullable: false),
                TextSize = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                UserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                NormalizedUserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                NormalizedEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                EmailConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                PasswordHash = table.Column<string>(type: "text", nullable: true),
                SecurityStamp = table.Column<string>(type: "text", nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "text", nullable: true),
                PhoneNumber = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                PhoneNumberConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                TwoFactorEnabled = table.Column<bool>(type: "boolean", nullable: false),
                LockoutEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LockoutEnabled = table.Column<bool>(type: "boolean", nullable: false),
                AccessFailedCount = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUsers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "DisplayPairings",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CodeHash = table.Column<byte[]>(type: "bytea", nullable: false),
                SecretHash = table.Column<byte[]>(type: "bytea", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                DeviceId = table.Column<Guid>(type: "uuid", nullable: true),
                RedeemedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DisplayPairings", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Tenants",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Country = table.Column<string>(type: "character(2)", fixedLength: true, maxLength: 2, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                LockedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LockReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                Plan = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                LegalName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                Street = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                PostalCode = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                City = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Phone = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                Email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                Website = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                VatId = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                CompanyRegisterNumber = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                CompanyRegisterCourt = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                AccountHolder = table.Column<string>(type: "character varying(70)", maxLength: 70, nullable: true),
                Iban = table.Column<string>(type: "character varying(34)", maxLength: 34, nullable: true),
                Bic = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: true),
                BusinessPurpose = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                SupervisoryAuthority = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                ChamberAndRules = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                DiscountLimitPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                SenderRulesSeeded = table.Column<bool>(type: "boolean", nullable: false),
                CashDiscountPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                LockAfterCheckout = table.Column<bool>(type: "boolean", nullable: false),
                EmbedAllowedOrigins = table.Column<List<string>>(type: "text[]", nullable: false, defaultValueSql: "'{}'")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Tenants", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AspNetRoleClaims",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                RoleId = table.Column<string>(type: "text", nullable: false),
                ClaimType = table.Column<string>(type: "text", nullable: true),
                ClaimValue = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalSchema: "aispa",
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserClaims",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                UserId = table.Column<string>(type: "text", nullable: false),
                ClaimType = table.Column<string>(type: "text", nullable: true),
                ClaimValue = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_AspNetUserClaims_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalSchema: "aispa",
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserLogins",
            schema: "aispa",
            columns: table => new
            {
                LoginProvider = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ProviderKey = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ProviderDisplayName = table.Column<string>(type: "text", nullable: true),
                UserId = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                table.ForeignKey(
                    name: "FK_AspNetUserLogins_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalSchema: "aispa",
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserPasskeys",
            schema: "aispa",
            columns: table => new
            {
                CredentialId = table.Column<byte[]>(type: "bytea", maxLength: 1024, nullable: false),
                UserId = table.Column<string>(type: "text", nullable: false),
                Data = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserPasskeys", x => x.CredentialId);
                table.ForeignKey(
                    name: "FK_AspNetUserPasskeys_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalSchema: "aispa",
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserRoles",
            schema: "aispa",
            columns: table => new
            {
                UserId = table.Column<string>(type: "text", nullable: false),
                RoleId = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId });
                table.ForeignKey(
                    name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalSchema: "aispa",
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AspNetUserRoles_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalSchema: "aispa",
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserTokens",
            schema: "aispa",
            columns: table => new
            {
                UserId = table.Column<string>(type: "text", nullable: false),
                LoginProvider = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Value = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                table.ForeignKey(
                    name: "FK_AspNetUserTokens_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalSchema: "aispa",
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AbsenceRequests",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<int>(type: "integer", nullable: false),
                From = table.Column<DateOnly>(type: "date", nullable: false),
                Until = table.Column<DateOnly>(type: "date", nullable: false),
                Note = table.Column<string>(type: "text", nullable: true),
                RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                State = table.Column<int>(type: "integer", nullable: false),
                DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                DecidedByUserId = table.Column<string>(type: "text", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AbsenceRequests", x => x.Id);
                table.ForeignKey(
                    name: "FK_AbsenceRequests_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "AccountingSettings",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Country = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                DatevConsultantNumber = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true),
                DatevClientNumber = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true),
                AccountLength = table.Column<int>(type: "integer", nullable: false),
                FiscalYearStartMonth = table.Column<int>(type: "integer", nullable: false),
                TransitAccount = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                CashAccount = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                CardAccount = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                InstantTransferAccount = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                VoucherAccount = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                CashTransferAccount = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                DigitalEuroAccount = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                TreatwellAccount = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                CashShortageAccount = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                CashSurplusAccount = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                TipsAccount = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                DatevTaxKeys = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                SwissTaxCodes = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                RevenueAccountCodes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AccountingSettings", x => x.Id);
                table.ForeignKey(
                    name: "FK_AccountingSettings_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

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

        migrationBuilder.CreateTable(
            name: "AiUsageDay",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Day = table.Column<DateOnly>(type: "date", nullable: false),
                Task = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Calls = table.Column<int>(type: "integer", nullable: false),
                InputTokens = table.Column<long>(type: "bigint", nullable: false),
                OutputTokens = table.Column<long>(type: "bigint", nullable: false),
                CacheReadTokens = table.Column<long>(type: "bigint", nullable: false),
                CacheWriteTokens = table.Column<long>(type: "bigint", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AiUsageDay", x => x.Id);
                table.ForeignKey(
                    name: "FK_AiUsageDay_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "AppointmentReminders",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AppointmentId = table.Column<Guid>(type: "uuid", nullable: false),
                Stage = table.Column<int>(type: "integer", nullable: false),
                AppointmentStart = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Channel = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                State = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                BundledWithId = table.Column<Guid>(type: "uuid", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AppointmentReminders", x => x.Id);
                table.ForeignKey(
                    name: "FK_AppointmentReminders_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "BusinessContacts",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Category = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Designation = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                Company = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                ContactPerson = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                Phone = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                Mobile = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                Email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                Address = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                Responsibility = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                CustomerNumber = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                Insurer = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                PolicyNumber = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                Coverage = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                ClaimsHotline = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                AllLocations = table.Column<bool>(type: "boolean", nullable: false),
                Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                Visibility = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                ArchivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BusinessContacts", x => x.Id);
                table.ForeignKey(
                    name: "FK_BusinessContacts_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "CalendarFeeds",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Channel = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                Token = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CalendarFeeds", x => x.Id);
                table.ForeignKey(
                    name: "FK_CalendarFeeds_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "CategoryRebookIntervals",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Category = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                Days = table.Column<int>(type: "integer", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CategoryRebookIntervals", x => x.Id);
                table.ForeignKey(
                    name: "FK_CategoryRebookIntervals_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ChannelBookings",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Channel = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                ExternalId = table.Column<string>(type: "character varying(600)", maxLength: 600, nullable: false),
                AppointmentId = table.Column<Guid>(type: "uuid", nullable: true),
                InboundMailId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChannelBookings", x => x.Id);
                table.ForeignKey(
                    name: "FK_ChannelBookings_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ChannelMappings",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Channel = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                ExternalName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                NormalizedName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                TargetId = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChannelMappings", x => x.Id);
                table.ForeignKey(
                    name: "FK_ChannelMappings_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ClaudeKeySetting",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ProtectedKey = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                Provider = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, defaultValue: "Anthropic"),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ClaudeKeySetting", x => x.Id);
                table.ForeignKey(
                    name: "FK_ClaudeKeySetting_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Customers",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                FirstName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                LastName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                PreferredName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Salutation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                Pronouns = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                TitlesBefore = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                TitlesAfter = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                TitleInGreeting = table.Column<bool>(type: "boolean", nullable: true),
                Street = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                PostalCode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                City = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Country = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                Phone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                BirthDate = table.Column<DateOnly>(type: "date", nullable: true),
                Note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                BillingName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                BillingAddress = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                BillingVatId = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                DiscountPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                DiscountScope = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                DiscountApprovedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                PreferredEmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                PreferredEmployeeFixed = table.Column<bool>(type: "boolean", nullable: false),
                PreferredWeekdays = table.Column<int>(type: "integer", nullable: false),
                PreferredFrom = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                PreferredUntil = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                PreferredGender = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                ReceptionNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                Language = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                CreatedFromChannel = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                AssignmentOpen = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Customers", x => x.Id);
                table.ForeignKey(
                    name: "FK_Customers_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "DeviceSignInCodes",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CodeHash = table.Column<byte[]>(type: "bytea", nullable: false),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                SecurityStamp = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UsedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DeviceSignInCodes", x => x.Id);
                table.ForeignKey(
                    name: "FK_DeviceSignInCodes_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalSchema: "aispa",
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_DeviceSignInCodes_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "DisplayDevices",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                PairedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                PairedBy = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                LastSeenAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DisplayDevices", x => x.Id);
                table.ForeignKey(
                    name: "FK_DisplayDevices_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "DutyTypes",
            schema: "hr",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Key = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                RequiredCertificate = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                MinimumOnDuty = table.Column<int>(type: "integer", nullable: true),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DutyTypes", x => x.Id);
                table.ForeignKey(
                    name: "FK_DutyTypes_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Employees",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                DisplayName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                PreferredName = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                Color = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                Languages = table.Column<List<string>>(type: "text[]", nullable: false),
                Gender = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Employees", x => x.Id);
                table.ForeignKey(
                    name: "FK_Employees_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Exports",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                Format = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                RowCount = table.Column<int>(type: "integer", nullable: false),
                Filter = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Exports", x => x.Id);
                table.ForeignKey(
                    name: "FK_Exports_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "HandbookEntries",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Text = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                Area = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                RemindAtDayStart = table.Column<bool>(type: "boolean", nullable: false),
                Days = table.Column<int>(type: "integer", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HandbookEntries", x => x.Id);
                table.ForeignKey(
                    name: "FK_HandbookEntries_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Imports",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                FileName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                RowCount = table.Column<int>(type: "integer", nullable: false),
                Created = table.Column<int>(type: "integer", nullable: false),
                Merged = table.Column<int>(type: "integer", nullable: false),
                Skipped = table.Column<int>(type: "integer", nullable: false),
                Failed = table.Column<int>(type: "integer", nullable: false),
                FileHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Imports", x => x.Id);
                table.ForeignKey(
                    name: "FK_Imports_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "IntakeRoutes",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Channel = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Address = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                SenderId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IntakeRoutes", x => x.Id);
                table.ForeignKey(
                    name: "FK_IntakeRoutes_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Invitations",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TokenHash = table.Column<byte[]>(type: "bytea", nullable: false),
                Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                DisplayName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Role = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                AllLocations = table.Column<bool>(type: "boolean", nullable: false),
                LocationIds = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                AccessExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                AmountReports = table.Column<bool>(type: "boolean", nullable: false),
                PlainReports = table.Column<bool>(type: "boolean", nullable: false),
                CreatedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                AcceptedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                AcceptedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Invitations", x => x.Id);
                table.ForeignKey(
                    name: "FK_Invitations_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Locations",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                TimeZone = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Currency = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                Region = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: true),
                Street = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                PostalCode = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                City = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Phone = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                Email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                Directions = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                LegalName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                VatId = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                CompanyRegisterNumber = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                CompanyRegisterCourt = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                GuestMessageDelayMinutes = table.Column<int>(type: "integer", nullable: false),
                ClosedFrom = table.Column<DateOnly>(type: "date", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Locations", x => x.Id);
                table.ForeignKey(
                    name: "FK_Locations_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "MarketingConsents",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                Email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                Language = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                State = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Source = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ConfirmedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                WithdrawnAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MarketingConsents", x => x.Id);
                table.ForeignKey(
                    name: "FK_MarketingConsents_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "PaymentAccounts",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Mode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                ConnectAccountId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                ConnectChargesEnabled = table.Column<bool>(type: "boolean", nullable: false),
                ConnectDetailsSubmitted = table.Column<bool>(type: "boolean", nullable: false),
                ConnectPreparing = table.Column<bool>(type: "boolean", nullable: false),
                ConnectOnboardingUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                ConnectOnboardingExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ProtectedSecretKey = table.Column<string>(type: "text", nullable: true),
                ProtectedWebhookSecret = table.Column<string>(type: "text", nullable: true),
                SecretKeyHint = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                AccountName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                CheckedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PaymentAccounts", x => x.Id);
                table.ForeignKey(
                    name: "FK_PaymentAccounts_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "PayrollSettings",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Country = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                DatevConsultantNumber = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true),
                DatevClientNumber = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true),
                NightStart = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                NightEnd = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                HoursWageType = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                SundayWageType = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                HolidayWageType = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                NightWageType = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                VacationWageType = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                SickWageType = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                TrainingWageType = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PayrollSettings", x => x.Id);
                table.ForeignKey(
                    name: "FK_PayrollSettings_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Promotions",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                GuestText = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                ValidUntil = table.Column<DateOnly>(type: "date", nullable: false),
                AllLocations = table.Column<bool>(type: "boolean", nullable: false),
                DiscountPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                DiscountAmount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                Scope = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                LeadHours = table.Column<int>(type: "integer", nullable: true),
                OffPeakSlots = table.Column<int>(type: "integer", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                ArchivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Promotions", x => x.Id);
                table.CheckConstraint("CK_Promotions_Discount", "(\"DiscountPercent\" IS NOT NULL AND \"DiscountAmount\" IS NULL) OR (\"DiscountPercent\" IS NULL AND \"DiscountAmount\" IS NOT NULL)");
                table.ForeignKey(
                    name: "FK_Promotions_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Qualifications",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Qualifications", x => x.Id);
                table.ForeignKey(
                    name: "FK_Qualifications_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RebookReminders",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                TreatmentId = table.Column<Guid>(type: "uuid", nullable: false),
                AfterAppointmentId = table.Column<Guid>(type: "uuid", nullable: false),
                State = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Text = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                AiWritten = table.Column<bool>(type: "boolean", nullable: false),
                Error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RebookReminders", x => x.Id);
                table.ForeignKey(
                    name: "FK_RebookReminders_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RebookSettings",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Enabled = table.Column<bool>(type: "boolean", nullable: false),
                DefaultDays = table.Column<int>(type: "integer", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RebookSettings", x => x.Id);
                table.ForeignKey(
                    name: "FK_RebookSettings_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RecentCustomers",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                OpenedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RecentCustomers", x => x.Id);
                table.ForeignKey(
                    name: "FK_RecentCustomers_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ReminderSettings",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Enabled = table.Column<bool>(type: "boolean", nullable: false),
                FirstHoursBefore = table.Column<int>(type: "integer", nullable: false),
                SecondHoursBefore = table.Column<int>(type: "integer", nullable: false),
                Channel = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                WhatsAppTemplate = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                WhatsAppTemplateLanguage = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReminderSettings", x => x.Id);
                table.ForeignKey(
                    name: "FK_ReminderSettings_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RevenueAccounts",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                CostCenter = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RevenueAccounts", x => x.Id);
                table.ForeignKey(
                    name: "FK_RevenueAccounts_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "SenderRules",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Pattern = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                Platform = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Handling = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Active = table.Column<bool>(type: "boolean", nullable: false),
                Note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SenderRules", x => x.Id);
                table.ForeignKey(
                    name: "FK_SenderRules_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "SentDocuments",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                TargetId = table.Column<Guid>(type: "uuid", nullable: false),
                Channel = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false, defaultValue: "mail"),
                To = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                Subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SentBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SentDocuments", x => x.Id);
                table.ForeignKey(
                    name: "FK_SentDocuments_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "SharedDevices",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TokenHash = table.Column<byte[]>(type: "bytea", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                RegisteredByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                IdleMinutes = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                LastUsedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SharedDevices", x => x.Id);
                table.ForeignKey(
                    name: "FK_SharedDevices_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StaffAccess",
            schema: "aispa",
            columns: table => new
            {
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                Role = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                AllLocations = table.Column<bool>(type: "boolean", nullable: false),
                LocationIds = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ExpiryNoticeFor = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                AmountReports = table.Column<bool>(type: "boolean", nullable: false),
                PlainReports = table.Column<bool>(type: "boolean", nullable: false),
                ReportMails = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StaffAccess", x => x.UserId);
                table.ForeignKey(
                    name: "FK_StaffAccess_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalSchema: "aispa",
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_StaffAccess_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StaffPins",
            schema: "aispa",
            columns: table => new
            {
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                PinHash = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Length = table.Column<int>(type: "integer", nullable: true),
                FailedAttempts = table.Column<int>(type: "integer", nullable: false),
                LockedUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StaffPins", x => x.UserId);
                table.ForeignKey(
                    name: "FK_StaffPins_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalSchema: "aispa",
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_StaffPins_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StockCodeCounter",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Next = table.Column<long>(type: "bigint", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StockCodeCounter", x => x.Id);
                table.ForeignKey(
                    name: "FK_StockCodeCounter_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StockSuppliers",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                ContactPerson = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                Email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                Phone = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                LeadTimeDays = table.Column<int>(type: "integer", nullable: true),
                MinimumOrderValue = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                OrderChannel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StockSuppliers", x => x.Id);
                table.ForeignKey(
                    name: "FK_StockSuppliers_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TestTseClientState",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ClientId = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                PrivateKey = table.Column<string>(type: "text", nullable: false),
                PublicKey = table.Column<string>(type: "text", nullable: false),
                TransactionCounter = table.Column<long>(type: "bigint", nullable: false),
                SignatureCounter = table.Column<long>(type: "bigint", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TestTseClientState", x => x.Id);
                table.ForeignKey(
                    name: "FK_TestTseClientState_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TestTseLog",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ClientId = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                TransactionNumber = table.Column<long>(type: "bigint", nullable: false),
                SignatureCounter = table.Column<long>(type: "bigint", nullable: false),
                Start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                End = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ProcessType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                ProcessData = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                Signature = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TestTseLog", x => x.Id);
                table.ForeignKey(
                    name: "FK_TestTseLog_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ThirdPartyVoucherIssuers",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                NormalizedName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                ReceptionNote = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                NumberRequired = table.Column<bool>(type: "boolean", nullable: false),
                BalanceStaysWithIssuer = table.Column<bool>(type: "boolean", nullable: false),
                IsServiceVoucher = table.Column<bool>(type: "boolean", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                IsOther = table.Column<bool>(type: "boolean", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ThirdPartyVoucherIssuers", x => x.Id);
                table.ForeignKey(
                    name: "FK_ThirdPartyVoucherIssuers_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TreatmentRebookIntervals",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TreatmentId = table.Column<Guid>(type: "uuid", nullable: false),
                Days = table.Column<int>(type: "integer", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TreatmentRebookIntervals", x => x.Id);
                table.ForeignKey(
                    name: "FK_TreatmentRebookIntervals_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Treatments",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                DurationMinutes = table.Column<int>(type: "integer", nullable: false),
                PreparationMinutes = table.Column<int>(type: "integer", nullable: false),
                FollowUpMinutes = table.Column<int>(type: "integer", nullable: false),
                HandsOnMinutes = table.Column<int>(type: "integer", nullable: false),
                ProcessingMinutes = table.Column<int>(type: "integer", nullable: false),
                Price = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                Category = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                NoShowFeePercent = table.Column<int>(type: "integer", nullable: true),
                DepositPercent = table.Column<int>(type: "integer", nullable: true),
                GuestHint = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                CheckAnamnesis = table.Column<bool>(type: "boolean", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Treatments", x => x.Id);
                table.ForeignKey(
                    name: "FK_Treatments_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "VatIdChecks",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                VatId = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                RequesterVatId = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                Address = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                ConsultationNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                Message = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CheckedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VatIdChecks", x => x.Id);
                table.ForeignKey(
                    name: "FK_VatIdChecks_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "CustomerEmails",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                Address = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                NormalizedAddress = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomerEmails", x => x.Id);
                table.ForeignKey(
                    name: "FK_CustomerEmails_Customers_CustomerId",
                    column: x => x.CustomerId,
                    principalSchema: "aispa",
                    principalTable: "Customers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_CustomerEmails_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "CustomerFlagDismissals",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                DismissedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomerFlagDismissals", x => x.Id);
                table.ForeignKey(
                    name: "FK_CustomerFlagDismissals_Customers_CustomerId",
                    column: x => x.CustomerId,
                    principalSchema: "aispa",
                    principalTable: "Customers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_CustomerFlagDismissals_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "CustomerFlags",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                RemovedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                RemovedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomerFlags", x => x.Id);
                table.ForeignKey(
                    name: "FK_CustomerFlags_Customers_CustomerId",
                    column: x => x.CustomerId,
                    principalSchema: "aispa",
                    principalTable: "Customers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_CustomerFlags_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "CustomerNameChanges",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                OldName = table.Column<string>(type: "character varying(201)", maxLength: 201, nullable: false),
                NewName = table.Column<string>(type: "character varying(201)", maxLength: 201, nullable: false),
                ChangedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ChangedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomerNameChanges", x => x.Id);
                table.ForeignKey(
                    name: "FK_CustomerNameChanges_Customers_CustomerId",
                    column: x => x.CustomerId,
                    principalSchema: "aispa",
                    principalTable: "Customers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_CustomerNameChanges_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "CustomerPreferences",
            schema: "aispa",
            columns: table => new
            {
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                Pressure = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Scent = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                RoomTemperature = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Music = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                PrefersQuiet = table.Column<bool>(type: "boolean", nullable: true),
                FocusAreas = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                AvoidAreas = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                Other = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomerPreferences", x => x.CustomerId);
                table.ForeignKey(
                    name: "FK_CustomerPreferences_Customers_CustomerId",
                    column: x => x.CustomerId,
                    principalSchema: "aispa",
                    principalTable: "Customers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_CustomerPreferences_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "HealthDataAccesses",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                AppointmentId = table.Column<Guid>(type: "uuid", nullable: true),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                Purpose = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HealthDataAccesses", x => x.Id);
                table.ForeignKey(
                    name: "FK_HealthDataAccesses_Customers_CustomerId",
                    column: x => x.CustomerId,
                    principalSchema: "aispa",
                    principalTable: "Customers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_HealthDataAccesses_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "EmployeeCosts",
            schema: "aispa",
            columns: table => new
            {
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                HourlyCost = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EmployeeCosts", x => x.EmployeeId);
                table.ForeignKey(
                    name: "FK_EmployeeCosts_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalSchema: "aispa",
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_EmployeeCosts_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "EmployeeLeaveEntitlements",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                Year = table.Column<int>(type: "integer", nullable: false),
                Days = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: true),
                CarriedOver = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EmployeeLeaveEntitlements", x => x.Id);
                table.ForeignKey(
                    name: "FK_EmployeeLeaveEntitlements_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalSchema: "aispa",
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_EmployeeLeaveEntitlements_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "EmployeePayrolls",
            schema: "aispa",
            columns: table => new
            {
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                PersonnelNumber = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EmployeePayrolls", x => x.EmployeeId);
                table.ForeignKey(
                    name: "FK_EmployeePayrolls_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalSchema: "aispa",
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_EmployeePayrolls_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "HrEntries",
            schema: "hr",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                FollowUpOn = table.Column<DateOnly>(type: "date", nullable: true),
                FollowUpDone = table.Column<bool>(type: "boolean", nullable: false),
                ExpiresOn = table.Column<DateOnly>(type: "date", nullable: true),
                Payload = table.Column<byte[]>(type: "bytea", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HrEntries", x => x.Id);
                table.ForeignKey(
                    name: "FK_HrEntries_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalSchema: "aispa",
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_HrEntries_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RosterDays",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RosterDays", x => x.Id);
                table.ForeignKey(
                    name: "FK_RosterDays_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalSchema: "aispa",
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_RosterDays_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StaffCertificates",
            schema: "hr",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                IssuedOn = table.Column<DateOnly>(type: "date", nullable: true),
                ValidUntil = table.Column<DateOnly>(type: "date", nullable: true),
                IssuedBy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                RemindDays = table.Column<int>(type: "integer", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StaffCertificates", x => x.Id);
                table.ForeignKey(
                    name: "FK_StaffCertificates_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalSchema: "aispa",
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StaffCertificates_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StaffDuties",
            schema: "hr",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                DutyTypeId = table.Column<Guid>(type: "uuid", nullable: false),
                ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                ValidUntil = table.Column<DateOnly>(type: "date", nullable: true),
                DeputyId = table.Column<Guid>(type: "uuid", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StaffDuties", x => x.Id);
                table.ForeignKey(
                    name: "FK_StaffDuties_DutyTypes_DutyTypeId",
                    column: x => x.DutyTypeId,
                    principalSchema: "hr",
                    principalTable: "DutyTypes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StaffDuties_Employees_DeputyId",
                    column: x => x.DeputyId,
                    principalSchema: "aispa",
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StaffDuties_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalSchema: "aispa",
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StaffDuties_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StaffNotes",
            schema: "hr",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                Text = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                Visibility = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                ShowAsSymbol = table.Column<bool>(type: "boolean", nullable: false),
                ValidFrom = table.Column<DateOnly>(type: "date", nullable: true),
                ValidUntil = table.Column<DateOnly>(type: "date", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StaffNotes", x => x.Id);
                table.ForeignKey(
                    name: "FK_StaffNotes_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalSchema: "aispa",
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StaffNotes_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StaffPowers",
            schema: "hr",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                ValidUntil = table.Column<DateOnly>(type: "date", nullable: true),
                GrantedBy = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StaffPowers", x => x.Id);
                table.ForeignKey(
                    name: "FK_StaffPowers_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalSchema: "aispa",
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StaffPowers_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StaffRules",
            schema: "hr",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                ValidUntil = table.Column<DateOnly>(type: "date", nullable: true),
                LatestEnd = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                MaxHours = table.Column<decimal>(type: "numeric(4,2)", precision: 4, scale: 2, nullable: true),
                DaysOff = table.Column<int[]>(type: "integer[]", nullable: false),
                Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StaffRules", x => x.Id);
                table.ForeignKey(
                    name: "FK_StaffRules_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalSchema: "aispa",
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StaffRules_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "BriefingSummaries",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Text = table.Column<string>(type: "character varying(600)", maxLength: 600, nullable: true),
                RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BriefingSummaries", x => x.Id);
                table.ForeignKey(
                    name: "FK_BriefingSummaries_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_BriefingSummaries_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "BusinessContactLocations",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                BusinessContactId = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BusinessContactLocations", x => x.Id);
                table.ForeignKey(
                    name: "FK_BusinessContactLocations_BusinessContacts_BusinessContactId",
                    column: x => x.BusinessContactId,
                    principalSchema: "aispa",
                    principalTable: "BusinessContacts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_BusinessContactLocations_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_BusinessContactLocations_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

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

        migrationBuilder.CreateTable(
            name: "CalendarNotes",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                ResourceId = table.Column<Guid>(type: "uuid", nullable: true),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Text = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                Done = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CalendarNotes", x => x.Id);
                table.ForeignKey(
                    name: "FK_CalendarNotes_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_CalendarNotes_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "CalendarSubscriptions",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: true),
                Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Region = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                Preset = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                LastFetchAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastResult = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                LastError = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                NextCheckAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CalendarSubscriptions", x => x.Id);
                table.ForeignKey(
                    name: "FK_CalendarSubscriptions_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_CalendarSubscriptions_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "CashRegisters",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                Country = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                FiscalProvider = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                IsPractice = table.Column<bool>(type: "boolean", nullable: false),
                ReceiptHeader = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                PayeeName = table.Column<string>(type: "character varying(70)", maxLength: 70, nullable: true),
                Iban = table.Column<string>(type: "character varying(34)", maxLength: 34, nullable: true),
                Bic = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: true),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                LastReceiptNumber = table.Column<long>(type: "bigint", nullable: false),
                LastReceiptAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LongOutageSince = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LongOutageReenteredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                TurnoverCounter = table.Column<long>(type: "bigint", nullable: false),
                LastChainValue = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                TurnoverKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                CertificateSerial = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                SignatureDeviceFailedSince = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                SiteId = table.Column<Guid>(type: "uuid", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CashRegisters", x => x.Id);
                table.ForeignKey(
                    name: "FK_CashRegisters_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_CashRegisters_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Closures",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                FromDate = table.Column<DateOnly>(type: "date", nullable: false),
                FromTime = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                UntilDate = table.Column<DateOnly>(type: "date", nullable: false),
                UntilTime = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                InternalReason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                GuestText = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                CreatedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                CreatedByName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Closures", x => x.Id);
                table.ForeignKey(
                    name: "FK_Closures_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Closures_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "EmployeeWorkingHours",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                Day = table.Column<int>(type: "integer", nullable: false),
                Start = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                End = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EmployeeWorkingHours", x => x.Id);
                table.ForeignKey(
                    name: "FK_EmployeeWorkingHours_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalSchema: "aispa",
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_EmployeeWorkingHours_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_EmployeeWorkingHours_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Equipment",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Equipment", x => x.Id);
                table.ForeignKey(
                    name: "FK_Equipment_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Equipment_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "LocationCostSettings",
            schema: "aispa",
            columns: table => new
            {
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                CleaningHourlyCost = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                DefaultStaffHourlyCost = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                OtherMonthlyCosts = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                PlannedUtilizationPercent = table.Column<int>(type: "integer", nullable: false),
                StaffProductivityPercent = table.Column<int>(type: "integer", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LocationCostSettings", x => x.LocationId);
                table.ForeignKey(
                    name: "FK_LocationCostSettings_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_LocationCostSettings_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "LocationOnlineSettings",
            schema: "aispa",
            columns: table => new
            {
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                BookingEnabled = table.Column<bool>(type: "boolean", nullable: false),
                MinLeadMinutes = table.Column<int>(type: "integer", nullable: false),
                MaxDaysAhead = table.Column<int>(type: "integer", nullable: false),
                CancellationDeadlineHours = table.Column<int>(type: "integer", nullable: false),
                SlotStepMinutes = table.Column<int>(type: "integer", nullable: false),
                GuestNote = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                NoShowFeePercent = table.Column<int>(type: "integer", nullable: false),
                CardHoldHours = table.Column<int>(type: "integer", nullable: false),
                NoShowFeeNewCustomersOnly = table.Column<bool>(type: "boolean", nullable: false),
                DepositPercent = table.Column<int>(type: "integer", nullable: false),
                CancellationPolicy = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LocationOnlineSettings", x => x.LocationId);
                table.ForeignKey(
                    name: "FK_LocationOnlineSettings_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_LocationOnlineSettings_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "LocationOpeningHours",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                Day = table.Column<int>(type: "integer", nullable: false),
                Opens = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                Closes = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LocationOpeningHours", x => x.Id);
                table.ForeignKey(
                    name: "FK_LocationOpeningHours_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_LocationOpeningHours_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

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

        migrationBuilder.CreateTable(
            name: "ManagementAnalyses",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                From = table.Column<DateOnly>(type: "date", nullable: false),
                Until = table.Column<DateOnly>(type: "date", nullable: false),
                Compare = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                Amounts = table.Column<bool>(type: "boolean", nullable: false),
                FullCosts = table.Column<bool>(type: "boolean", nullable: false),
                Focus = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                Question = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                Fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                ResultJson = table.Column<string>(type: "text", nullable: true),
                RequestedBy = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ManagementAnalyses", x => x.Id);
                table.ForeignKey(
                    name: "FK_ManagementAnalyses_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ManagementAnalyses_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ManagementSummaries",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                From = table.Column<DateOnly>(type: "date", nullable: false),
                Until = table.Column<DateOnly>(type: "date", nullable: false),
                Amounts = table.Column<bool>(type: "boolean", nullable: false),
                FullCosts = table.Column<bool>(type: "boolean", nullable: false),
                Compare = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Text = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ManagementSummaries", x => x.Id);
                table.ForeignKey(
                    name: "FK_ManagementSummaries_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ManagementSummaries_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "PaymentTerminals",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Provider = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Address = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                Protocol = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PaymentTerminals", x => x.Id);
                table.ForeignKey(
                    name: "FK_PaymentTerminals_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PaymentTerminals_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "PurchaseOrders",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Number = table.Column<int>(type: "integer", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                Supplier = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                OrderedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PurchaseOrders", x => x.Id);
                table.ForeignKey(
                    name: "FK_PurchaseOrders_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PurchaseOrders_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ReportMailings",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                From = table.Column<DateOnly>(type: "date", nullable: false),
                Until = table.Column<DateOnly>(type: "date", nullable: false),
                Recipients = table.Column<int>(type: "integer", nullable: false),
                SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReportMailings", x => x.Id);
                table.ForeignKey(
                    name: "FK_ReportMailings_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ReportMailings_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RosterDrafts",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                Reset = table.Column<bool>(type: "boolean", nullable: false),
                Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RosterDrafts", x => x.Id);
                table.ForeignKey(
                    name: "FK_RosterDrafts_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalSchema: "aispa",
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_RosterDrafts_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_RosterDrafts_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RosterPublications",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                From = table.Column<DateOnly>(type: "date", nullable: false),
                Until = table.Column<DateOnly>(type: "date", nullable: false),
                Days = table.Column<int>(type: "integer", nullable: false),
                PublishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                PublishedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RosterPublications", x => x.Id);
                table.ForeignKey(
                    name: "FK_RosterPublications_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_RosterPublications_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "SpaMailboxes",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: true),
                Address = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                Enabled = table.Column<bool>(type: "boolean", nullable: false),
                Host = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                Port = table.Column<int>(type: "integer", nullable: false),
                Security = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                UserName = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                Folder = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                ProcessedFolder = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                DirectoryTenantId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                ClientId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                SendReplies = table.Column<bool>(type: "boolean", nullable: false),
                SmtpHost = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                SmtpPort = table.Column<int>(type: "integer", nullable: false),
                SmtpSecurity = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                SaveSentCopy = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                SentFolder = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                PatternRecognition = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false, defaultValue: "RulesAndAi"),
                PatternModel = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false, defaultValue: "Default"),
                ProtectedSecret = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                LastCheckedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastError = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                LastSendError = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                LastCheck = table.Column<string>(type: "jsonb", nullable: true),
                ConsecutiveFailures = table.Column<int>(type: "integer", nullable: false),
                SendFailures = table.Column<int>(type: "integer", nullable: false),
                LastMailAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                EnabledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                TestMailId = table.Column<Guid>(type: "uuid", nullable: true),
                TestMailSentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                TestMailReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                TestMailError = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                AuthServerId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                Warning = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                LastSuccessAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ReadThrough = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                SignInRejected = table.Column<bool>(type: "boolean", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SpaMailboxes", x => x.Id);
                table.ForeignKey(
                    name: "FK_SpaMailboxes_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_SpaMailboxes_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TimeRecords",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                Start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                End = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Source = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TimeRecords", x => x.Id);
                table.CheckConstraint("CK_TimeRecords_Order", "\"End\" IS NULL OR \"Start\" < \"End\"");
                table.ForeignKey(
                    name: "FK_TimeRecords_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalSchema: "aispa",
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TimeRecords_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TimeRecords_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WhatsAppAccounts",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: true),
                Provider = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                PhoneNumber = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                PhoneNumberId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                AccountSid = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                ProtectedAccessToken = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                ProtectedAppSecret = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                ProtectedVerifyToken = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                Enabled = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                LastCheckedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastCheckOk = table.Column<bool>(type: "boolean", nullable: true),
                LastError = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                LastReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastSendError = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                LastSendErrorAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastRejectedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WhatsAppAccounts", x => x.Id);
                table.ForeignKey(
                    name: "FK_WhatsAppAccounts_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_WhatsAppAccounts_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "PromotionLocations",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PromotionId = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PromotionLocations", x => x.Id);
                table.ForeignKey(
                    name: "FK_PromotionLocations_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PromotionLocations_Promotions_PromotionId",
                    column: x => x.PromotionId,
                    principalSchema: "aispa",
                    principalTable: "Promotions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PromotionLocations_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "EmployeeQualifications",
            schema: "aispa",
            columns: table => new
            {
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                QualificationsId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EmployeeQualifications", x => new { x.EmployeeId, x.QualificationsId });
                table.ForeignKey(
                    name: "FK_EmployeeQualifications_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalSchema: "aispa",
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_EmployeeQualifications_Qualifications_QualificationsId",
                    column: x => x.QualificationsId,
                    principalSchema: "aispa",
                    principalTable: "Qualifications",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Articles",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Price = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                TaxCategory = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                RevenueAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                Category = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Articles", x => x.Id);
                table.ForeignKey(
                    name: "FK_Articles_RevenueAccounts_RevenueAccountId",
                    column: x => x.RevenueAccountId,
                    principalSchema: "aispa",
                    principalTable: "RevenueAccounts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Articles_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "AppointmentSeries",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                TreatmentId = table.Column<Guid>(type: "uuid", nullable: false),
                IntervalWeeks = table.Column<int>(type: "integer", nullable: false),
                Mode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Count = table.Column<int>(type: "integer", nullable: true),
                Until = table.Column<DateOnly>(type: "date", nullable: true),
                StartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                Problem = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                EndedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AppointmentSeries", x => x.Id);
                table.ForeignKey(
                    name: "FK_AppointmentSeries_Customers_CustomerId",
                    column: x => x.CustomerId,
                    principalSchema: "aispa",
                    principalTable: "Customers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AppointmentSeries_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalSchema: "aispa",
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AppointmentSeries_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AppointmentSeries_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AppointmentSeries_Treatments_TreatmentId",
                    column: x => x.TreatmentId,
                    principalSchema: "aispa",
                    principalTable: "Treatments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "PromotionTreatments",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PromotionId = table.Column<Guid>(type: "uuid", nullable: false),
                TreatmentId = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PromotionTreatments", x => x.Id);
                table.ForeignKey(
                    name: "FK_PromotionTreatments_Promotions_PromotionId",
                    column: x => x.PromotionId,
                    principalSchema: "aispa",
                    principalTable: "Promotions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PromotionTreatments_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PromotionTreatments_Treatments_TreatmentId",
                    column: x => x.TreatmentId,
                    principalSchema: "aispa",
                    principalTable: "Treatments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TreatmentLocationPrices",
            schema: "aispa",
            columns: table => new
            {
                TreatmentId = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                Price = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TreatmentLocationPrices", x => new { x.TreatmentId, x.LocationId });
                table.ForeignKey(
                    name: "FK_TreatmentLocationPrices_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_TreatmentLocationPrices_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TreatmentLocationPrices_Treatments_TreatmentId",
                    column: x => x.TreatmentId,
                    principalSchema: "aispa",
                    principalTable: "Treatments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TreatmentPosSettings",
            schema: "aispa",
            columns: table => new
            {
                TreatmentId = table.Column<Guid>(type: "uuid", nullable: false),
                TaxCategory = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                RevenueAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TreatmentPosSettings", x => x.TreatmentId);
                table.ForeignKey(
                    name: "FK_TreatmentPosSettings_RevenueAccounts_RevenueAccountId",
                    column: x => x.RevenueAccountId,
                    principalSchema: "aispa",
                    principalTable: "RevenueAccounts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TreatmentPosSettings_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TreatmentPosSettings_Treatments_TreatmentId",
                    column: x => x.TreatmentId,
                    principalSchema: "aispa",
                    principalTable: "Treatments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TreatmentPriceRules",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TreatmentId = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: true),
                Position = table.Column<int>(type: "integer", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Days = table.Column<int>(type: "integer", nullable: false),
                From = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                Until = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                Price = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TreatmentPriceRules", x => x.Id);
                table.ForeignKey(
                    name: "FK_TreatmentPriceRules_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_TreatmentPriceRules_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TreatmentPriceRules_Treatments_TreatmentId",
                    column: x => x.TreatmentId,
                    principalSchema: "aispa",
                    principalTable: "Treatments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TreatmentQualifications",
            schema: "aispa",
            columns: table => new
            {
                RequiredQualificationsId = table.Column<Guid>(type: "uuid", nullable: false),
                TreatmentId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TreatmentQualifications", x => new { x.RequiredQualificationsId, x.TreatmentId });
                table.ForeignKey(
                    name: "FK_TreatmentQualifications_Qualifications_RequiredQualificatio~",
                    column: x => x.RequiredQualificationsId,
                    principalSchema: "aispa",
                    principalTable: "Qualifications",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_TreatmentQualifications_Treatments_TreatmentId",
                    column: x => x.TreatmentId,
                    principalSchema: "aispa",
                    principalTable: "Treatments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Vouchers",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                InitialValue = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                Balance = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                TreatmentId = table.Column<Guid>(type: "uuid", nullable: true),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                ValidUntil = table.Column<DateOnly>(type: "date", nullable: true),
                Units = table.Column<int>(type: "integer", nullable: true),
                UnitsLeft = table.Column<int>(type: "integer", nullable: true),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: true),
                SoldOnReceiptId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Vouchers", x => x.Id);
                table.CheckConstraint("CK_Vouchers_Balance", "\"Balance\" >= 0 AND \"Balance\" <= \"InitialValue\"");
                table.ForeignKey(
                    name: "FK_Vouchers_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Vouchers_Treatments_TreatmentId",
                    column: x => x.TreatmentId,
                    principalSchema: "aispa",
                    principalTable: "Treatments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RosterDayEntries",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RosterDayId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: true),
                Start = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                End = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RosterDayEntries", x => x.Id);
                table.CheckConstraint("CK_RosterDayEntries_Work", "(\"Kind\" = 'Work') = (\"LocationId\" IS NOT NULL AND \"Start\" IS NOT NULL AND \"End\" IS NOT NULL AND \"Start\" < \"End\")");
                table.ForeignKey(
                    name: "FK_RosterDayEntries_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RosterDayEntries_RosterDays_RosterDayId",
                    column: x => x.RosterDayId,
                    principalSchema: "aispa",
                    principalTable: "RosterDays",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_RosterDayEntries_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StaffCertificateScans",
            schema: "hr",
            columns: table => new
            {
                CertificateId = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                FileName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                ContentType = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Content = table.Column<byte[]>(type: "bytea", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StaffCertificateScans", x => x.CertificateId);
                table.ForeignKey(
                    name: "FK_StaffCertificateScans_StaffCertificates_CertificateId",
                    column: x => x.CertificateId,
                    principalSchema: "hr",
                    principalTable: "StaffCertificates",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_StaffCertificateScans_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "CalendarSubscriptionDecisions",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SubscriptionId = table.Column<Guid>(type: "uuid", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Decision = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CalendarSubscriptionDecisions", x => x.Id);
                table.ForeignKey(
                    name: "FK_CalendarSubscriptionDecisions_CalendarSubscriptions_Subscri~",
                    column: x => x.SubscriptionId,
                    principalSchema: "aispa",
                    principalTable: "CalendarSubscriptions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_CalendarSubscriptionDecisions_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "CalendarSubscriptionEntries",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SubscriptionId = table.Column<Guid>(type: "uuid", nullable: false),
                From = table.Column<DateOnly>(type: "date", nullable: false),
                Until = table.Column<DateOnly>(type: "date", nullable: false),
                Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                AllDay = table.Column<bool>(type: "boolean", nullable: false),
                Scope = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                RegionNames = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                Source = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CalendarSubscriptionEntries", x => x.Id);
                table.ForeignKey(
                    name: "FK_CalendarSubscriptionEntries_CalendarSubscriptions_Subscript~",
                    column: x => x.SubscriptionId,
                    principalSchema: "aispa",
                    principalTable: "CalendarSubscriptions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_CalendarSubscriptionEntries_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "CalendarSubscriptionHidden",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SubscriptionId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CalendarSubscriptionHidden", x => x.Id);
                table.ForeignKey(
                    name: "FK_CalendarSubscriptionHidden_CalendarSubscriptions_Subscripti~",
                    column: x => x.SubscriptionId,
                    principalSchema: "aispa",
                    principalTable: "CalendarSubscriptions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_CalendarSubscriptionHidden_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "CalendarSubscriptionNotices",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SubscriptionId = table.Column<Guid>(type: "uuid", nullable: true),
                LocationId = table.Column<Guid>(type: "uuid", nullable: true),
                Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Text = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ResolvedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ForLeadership = table.Column<bool>(type: "boolean", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CalendarSubscriptionNotices", x => x.Id);
                table.ForeignKey(
                    name: "FK_CalendarSubscriptionNotices_CalendarSubscriptions_Subscript~",
                    column: x => x.SubscriptionId,
                    principalSchema: "aispa",
                    principalTable: "CalendarSubscriptions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_CalendarSubscriptionNotices_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Bills",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RegisterId = table.Column<Guid>(type: "uuid", nullable: false),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: true),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Bills", x => x.Id);
                table.ForeignKey(
                    name: "FK_Bills_CashRegisters_RegisterId",
                    column: x => x.RegisterId,
                    principalSchema: "aispa",
                    principalTable: "CashRegisters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Bills_Customers_CustomerId",
                    column: x => x.CustomerId,
                    principalSchema: "aispa",
                    principalTable: "Customers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Bills_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "CashMovements",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RegisterId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Amount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CashMovements", x => x.Id);
                table.ForeignKey(
                    name: "FK_CashMovements_CashRegisters_RegisterId",
                    column: x => x.RegisterId,
                    principalSchema: "aispa",
                    principalTable: "CashRegisters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_CashMovements_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "DayClosings",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RegisterId = table.Column<Guid>(type: "uuid", nullable: false),
                From = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CountedCash = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                Report = table.Column<string>(type: "jsonb", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DayClosings", x => x.Id);
                table.ForeignKey(
                    name: "FK_DayClosings_CashRegisters_RegisterId",
                    column: x => x.RegisterId,
                    principalSchema: "aispa",
                    principalTable: "CashRegisters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_DayClosings_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "FiscalCredential",
            schema: "aispa",
            columns: table => new
            {
                RegisterId = table.Column<Guid>(type: "uuid", nullable: false),
                ProtectedValues = table.Column<string>(type: "text", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FiscalCredential", x => x.RegisterId);
                table.ForeignKey(
                    name: "FK_FiscalCredential_CashRegisters_RegisterId",
                    column: x => x.RegisterId,
                    principalSchema: "aispa",
                    principalTable: "CashRegisters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_FiscalCredential_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Receipts",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ClosingYear = table.Column<int>(type: "integer", nullable: true),
                RegisterId = table.Column<Guid>(type: "uuid", nullable: false),
                Number = table.Column<long>(type: "bigint", nullable: false),
                Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                IssuedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                BillId = table.Column<Guid>(type: "uuid", nullable: true),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: true),
                Total = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                Change = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                Tip = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                TipEmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                SubstituteId = table.Column<Guid>(type: "uuid", nullable: true),
                SubstituteNumber = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                SubstituteIssuedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                VoidsReceiptId = table.Column<Guid>(type: "uuid", nullable: true),
                VoidReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                FiscalCode = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                FiscalSignature = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                SignatureDeviceFailed = table.Column<bool>(type: "boolean", nullable: false),
                SpaName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                CompanyLegalName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                CompanyVatId = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                CompanyRegisterNumber = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                CompanyRegisterCourt = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                CreatedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Receipts", x => x.Id);
                table.ForeignKey(
                    name: "FK_Receipts_CashRegisters_RegisterId",
                    column: x => x.RegisterId,
                    principalSchema: "aispa",
                    principalTable: "CashRegisters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Receipts_Receipts_VoidsReceiptId",
                    column: x => x.VoidsReceiptId,
                    principalSchema: "aispa",
                    principalTable: "Receipts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Receipts_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TestSignatureKey",
            schema: "aispa",
            columns: table => new
            {
                RegisterId = table.Column<Guid>(type: "uuid", nullable: false),
                PrivateKey = table.Column<string>(type: "text", nullable: false),
                Certificate = table.Column<string>(type: "text", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TestSignatureKey", x => x.RegisterId);
                table.ForeignKey(
                    name: "FK_TestSignatureKey_CashRegisters_RegisterId",
                    column: x => x.RegisterId,
                    principalSchema: "aispa",
                    principalTable: "CashRegisters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_TestSignatureKey_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TseExport",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RegisterId = table.Column<Guid>(type: "uuid", nullable: false),
                From = table.Column<DateOnly>(type: "date", nullable: false),
                Until = table.Column<DateOnly>(type: "date", nullable: false),
                Status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RequestedBy = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                FileName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Content = table.Column<byte[]>(type: "bytea", nullable: true),
                Error = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TseExport", x => x.Id);
                table.ForeignKey(
                    name: "FK_TseExport_CashRegisters_RegisterId",
                    column: x => x.RegisterId,
                    principalSchema: "aispa",
                    principalTable: "CashRegisters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TseExport_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TreatmentEquipment",
            schema: "aispa",
            columns: table => new
            {
                EquipmentId = table.Column<Guid>(type: "uuid", nullable: false),
                TreatmentId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TreatmentEquipment", x => new { x.EquipmentId, x.TreatmentId });
                table.ForeignKey(
                    name: "FK_TreatmentEquipment_Equipment_EquipmentId",
                    column: x => x.EquipmentId,
                    principalSchema: "aispa",
                    principalTable: "Equipment",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_TreatmentEquipment_Treatments_TreatmentId",
                    column: x => x.TreatmentId,
                    principalSchema: "aispa",
                    principalTable: "Treatments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "RosterDraftEntry",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RosterDraftId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: true),
                Start = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                End = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RosterDraftEntry", x => x.Id);
                table.ForeignKey(
                    name: "FK_RosterDraftEntry_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RosterDraftEntry_RosterDrafts_RosterDraftId",
                    column: x => x.RosterDraftId,
                    principalSchema: "aispa",
                    principalTable: "RosterDrafts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_RosterDraftEntry_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "InboundMails",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                MessageId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                Channel = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                WhatsAppAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                MailboxId = table.Column<Guid>(type: "uuid", nullable: true),
                From = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                FromName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                To = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                Subject = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                Body = table.Column<string>(type: "text", nullable: false),
                ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SenderVerified = table.Column<bool>(type: "boolean", nullable: false),
                Automated = table.Column<bool>(type: "boolean", nullable: false),
                AttachmentCount = table.Column<int>(type: "integer", nullable: false),
                AttachmentNames = table.Column<string>(type: "jsonb", nullable: false),
                ForwardedFrom = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                ReplyToAddress = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                AcknowledgedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                QueuedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ClaimedUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Language = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                Summary = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                Note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                LocationId = table.Column<Guid>(type: "uuid", nullable: true),
                TreatmentId = table.Column<Guid>(type: "uuid", nullable: true),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: true),
                CustomerConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                CustomerCandidates = table.Column<string>(type: "jsonb", nullable: false),
                AppointmentId = table.Column<Guid>(type: "uuid", nullable: true),
                GuestFirstName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                GuestLastName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                GuestPhone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                SuggestedSalutation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                SuggestedTitlesBefore = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                GuestEmail = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                Proposals = table.Column<string>(type: "jsonb", nullable: false),
                RequestedOn = table.Column<DateOnly>(type: "date", nullable: true),
                ReplyStatus = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                ReplyTo = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                ReplySubject = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                ReplyBody = table.Column<string>(type: "text", nullable: true),
                ProcessedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                RepliedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                TranslationState = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                TranslatedSubject = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                TranslatedBody = table.Column<string>(type: "text", nullable: true),
                ReplyTranslation = table.Column<string>(type: "text", nullable: true),
                ReplyTranslationOf = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                ReplyHistory = table.Column<string>(type: "jsonb", nullable: false),
                ReplyRevising = table.Column<bool>(type: "boolean", nullable: false),
                ReplyNotice = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                PreviousMailId = table.Column<Guid>(type: "uuid", nullable: true),
                RejectedStarts = table.Column<string>(type: "jsonb", nullable: false),
                ProposalRound = table.Column<int>(type: "integer", nullable: false),
                WishNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                Reproposing = table.Column<bool>(type: "boolean", nullable: false),
                PlatformReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                PlatformPayment = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                PrepaidAmount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                AcceptInPlatformPending = table.Column<bool>(type: "boolean", nullable: false),
                HeldStart = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                SenderRulePattern = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                SenderRuleId = table.Column<Guid>(type: "uuid", nullable: true),
                HeldAsPortal = table.Column<bool>(type: "boolean", nullable: false),
                HandledAsRequest = table.Column<bool>(type: "boolean", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InboundMails", x => x.Id);
                table.ForeignKey(
                    name: "FK_InboundMails_SpaMailboxes_MailboxId",
                    column: x => x.MailboxId,
                    principalSchema: "aispa",
                    principalTable: "SpaMailboxes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_InboundMails_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TimeRecordChanges",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TimeRecordId = table.Column<Guid>(type: "uuid", nullable: false),
                ChangedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ChangedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                ChangedByName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Action = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                OldStart = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                OldEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                NewStart = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                NewEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TimeRecordChanges", x => x.Id);
                table.ForeignKey(
                    name: "FK_TimeRecordChanges_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TimeRecordChanges_TimeRecords_TimeRecordId",
                    column: x => x.TimeRecordId,
                    principalSchema: "aispa",
                    principalTable: "TimeRecords",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Rooms",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                CleaningMinutes = table.Column<int>(type: "integer", nullable: false),
                Places = table.Column<int>(type: "integer", nullable: false),
                IsArea = table.Column<bool>(type: "boolean", nullable: false),
                AdmissionArticleId = table.Column<Guid>(type: "uuid", nullable: true),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Rooms", x => x.Id);
                table.ForeignKey(
                    name: "FK_Rooms_Articles_AdmissionArticleId",
                    column: x => x.AdmissionArticleId,
                    principalSchema: "aispa",
                    principalTable: "Articles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_Rooms_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Rooms_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StockItems",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Unit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                UnitCost = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                MinimumQuantity = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                ArticleId = table.Column<Guid>(type: "uuid", nullable: true),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                SupplierId = table.Column<Guid>(type: "uuid", nullable: true),
                SupplierArticleNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                PackUnit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                PackSize = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: true),
                CaseUnit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                PacksPerCase = table.Column<int>(type: "integer", nullable: true),
                TreatmentDose = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: true),
                ExpiryWarningDays = table.Column<int>(type: "integer", nullable: false, defaultValue: 30),
                Barcode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StockItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_StockItems_Articles_ArticleId",
                    column: x => x.ArticleId,
                    principalSchema: "aispa",
                    principalTable: "Articles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_StockItems_StockSuppliers_SupplierId",
                    column: x => x.SupplierId,
                    principalSchema: "aispa",
                    principalTable: "StockSuppliers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StockItems_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TreatmentRecommendedArticles",
            schema: "aispa",
            columns: table => new
            {
                TreatmentId = table.Column<Guid>(type: "uuid", nullable: false),
                ArticleId = table.Column<Guid>(type: "uuid", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TreatmentRecommendedArticles", x => new { x.TreatmentId, x.ArticleId });
                table.ForeignKey(
                    name: "FK_TreatmentRecommendedArticles_Articles_ArticleId",
                    column: x => x.ArticleId,
                    principalSchema: "aispa",
                    principalTable: "Articles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_TreatmentRecommendedArticles_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TreatmentRecommendedArticles_Treatments_TreatmentId",
                    column: x => x.TreatmentId,
                    principalSchema: "aispa",
                    principalTable: "Treatments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CardPayments",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                BillId = table.Column<Guid>(type: "uuid", nullable: false),
                TerminalId = table.Column<Guid>(type: "uuid", nullable: false),
                Amount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                Currency = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Message = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                CardBrand = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                MaskedPan = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                AuthorizationCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                Reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                ReceiptId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CardPayments", x => x.Id);
                table.ForeignKey(
                    name: "FK_CardPayments_Bills_BillId",
                    column: x => x.BillId,
                    principalSchema: "aispa",
                    principalTable: "Bills",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_CardPayments_PaymentTerminals_TerminalId",
                    column: x => x.TerminalId,
                    principalSchema: "aispa",
                    principalTable: "PaymentTerminals",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_CardPayments_Receipts_ReceiptId",
                    column: x => x.ReceiptId,
                    principalSchema: "aispa",
                    principalTable: "Receipts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_CardPayments_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ReceiptLine",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ReceiptId = table.Column<Guid>(type: "uuid", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                Description = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                Quantity = table.Column<int>(type: "integer", nullable: false),
                Amount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                Discount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                DiscountNote = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                TaxCategory = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                TaxPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                RevenueAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                BillLineId = table.Column<Guid>(type: "uuid", nullable: true),
                AppointmentId = table.Column<Guid>(type: "uuid", nullable: true),
                VoucherId = table.Column<Guid>(type: "uuid", nullable: true),
                DepositId = table.Column<Guid>(type: "uuid", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReceiptLine", x => x.Id);
                table.ForeignKey(
                    name: "FK_ReceiptLine_Receipts_ReceiptId",
                    column: x => x.ReceiptId,
                    principalSchema: "aispa",
                    principalTable: "Receipts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ReceiptLine_RevenueAccounts_RevenueAccountId",
                    column: x => x.RevenueAccountId,
                    principalSchema: "aispa",
                    principalTable: "RevenueAccounts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ReceiptLine_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ReceiptPayment",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ReceiptId = table.Column<Guid>(type: "uuid", nullable: false),
                Method = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Amount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                VoucherId = table.Column<Guid>(type: "uuid", nullable: true),
                Reference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReceiptPayment", x => x.Id);
                table.ForeignKey(
                    name: "FK_ReceiptPayment_Receipts_ReceiptId",
                    column: x => x.ReceiptId,
                    principalSchema: "aispa",
                    principalTable: "Receipts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ReceiptPayment_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ReceiptRecipients",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ReceiptId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Address = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                VatId = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                VatIdCheckId = table.Column<Guid>(type: "uuid", nullable: true),
                AddedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReceiptRecipients", x => x.Id);
                table.ForeignKey(
                    name: "FK_ReceiptRecipients_Receipts_ReceiptId",
                    column: x => x.ReceiptId,
                    principalSchema: "aispa",
                    principalTable: "Receipts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ReceiptRecipients_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ReceiptRecipients_VatIdChecks_VatIdCheckId",
                    column: x => x.VatIdCheckId,
                    principalSchema: "aispa",
                    principalTable: "VatIdChecks",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RegisterConfirmation",
            schema: "aispa",
            columns: table => new
            {
                RegisterId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<int>(type: "integer", nullable: false),
                YearKey = table.Column<int>(type: "integer", nullable: false),
                ReceiptId = table.Column<Guid>(type: "uuid", nullable: true),
                ConfirmedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ConfirmedBy = table.Column<string>(type: "text", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RegisterConfirmation", x => new { x.RegisterId, x.Kind, x.YearKey });
                table.ForeignKey(
                    name: "FK_RegisterConfirmation_CashRegisters_RegisterId",
                    column: x => x.RegisterId,
                    principalSchema: "aispa",
                    principalTable: "CashRegisters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_RegisterConfirmation_Receipts_ReceiptId",
                    column: x => x.ReceiptId,
                    principalSchema: "aispa",
                    principalTable: "Receipts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RegisterConfirmation_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Appointments",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                TreatmentId = table.Column<Guid>(type: "uuid", nullable: false),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                GroupId = table.Column<Guid>(type: "uuid", nullable: true),
                SeriesId = table.Column<Guid>(type: "uuid", nullable: true),
                Source = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                LateMinutes = table.Column<int>(type: "integer", nullable: true),
                PlaceholderGuest = table.Column<int>(type: "integer", nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                RoomId = table.Column<Guid>(type: "uuid", nullable: false),
                EquipmentId = table.Column<Guid>(type: "uuid", nullable: true),
                Start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                End = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                BlockedFrom = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                BlockedUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                PreparationMinutes = table.Column<int>(type: "integer", nullable: false),
                FollowUpMinutes = table.Column<int>(type: "integer", nullable: false),
                ExtraFollowUpMinutes = table.Column<int>(type: "integer", nullable: false),
                HandsOnMinutes = table.Column<int>(type: "integer", nullable: false),
                ProcessingMinutes = table.Column<int>(type: "integer", nullable: false),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Price = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                Note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                VoucherId = table.Column<Guid>(type: "uuid", nullable: true),
                CancelReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                CancelledByBusiness = table.Column<bool>(type: "boolean", nullable: false),
                CancelledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                PlatformPayment = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                PrepaidAmount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                AcceptInPlatformPending = table.Column<bool>(type: "boolean", nullable: false),
                ConfirmedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                HeldSince = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                HoldRemindAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                HoldAnsweredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                HoldMailId = table.Column<Guid>(type: "uuid", nullable: true),
                StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                FinishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                GuestMoves = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Appointments", x => x.Id);
                table.ForeignKey(
                    name: "FK_Appointments_AppointmentSeries_SeriesId",
                    column: x => x.SeriesId,
                    principalSchema: "aispa",
                    principalTable: "AppointmentSeries",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_Appointments_Customers_CustomerId",
                    column: x => x.CustomerId,
                    principalSchema: "aispa",
                    principalTable: "Customers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Appointments_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalSchema: "aispa",
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Appointments_Equipment_EquipmentId",
                    column: x => x.EquipmentId,
                    principalSchema: "aispa",
                    principalTable: "Equipment",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Appointments_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Appointments_Rooms_RoomId",
                    column: x => x.RoomId,
                    principalSchema: "aispa",
                    principalTable: "Rooms",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Appointments_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Appointments_Treatments_TreatmentId",
                    column: x => x.TreatmentId,
                    principalSchema: "aispa",
                    principalTable: "Treatments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Appointments_Vouchers_VoucherId",
                    column: x => x.VoucherId,
                    principalSchema: "aispa",
                    principalTable: "Vouchers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "AreaVisits",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                RoomId = table.Column<Guid>(type: "uuid", nullable: false),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                PlaceholderGuest = table.Column<int>(type: "integer", nullable: true),
                Persons = table.Column<int>(type: "integer", nullable: false),
                From = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                IsCancelled = table.Column<bool>(type: "boolean", nullable: false),
                GroupId = table.Column<Guid>(type: "uuid", nullable: true),
                Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AreaVisits", x => x.Id);
                table.ForeignKey(
                    name: "FK_AreaVisits_Customers_CustomerId",
                    column: x => x.CustomerId,
                    principalSchema: "aispa",
                    principalTable: "Customers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AreaVisits_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AreaVisits_Rooms_RoomId",
                    column: x => x.RoomId,
                    principalSchema: "aispa",
                    principalTable: "Rooms",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AreaVisits_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RoomApprovals",
            schema: "aispa",
            columns: table => new
            {
                RoomId = table.Column<Guid>(type: "uuid", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "DayStart"),
                ApprovedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ApprovedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                RecordedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RoomApprovals", x => new { x.RoomId, x.Date, x.Kind });
                table.ForeignKey(
                    name: "FK_RoomApprovals_Rooms_RoomId",
                    column: x => x.RoomId,
                    principalSchema: "aispa",
                    principalTable: "Rooms",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RoomApprovals_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RoomClosures",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RoomId = table.Column<Guid>(type: "uuid", nullable: false),
                FromDate = table.Column<DateOnly>(type: "date", nullable: false),
                FromTime = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                UntilDate = table.Column<DateOnly>(type: "date", nullable: false),
                UntilTime = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                CreatedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                CreatedByName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RoomClosures", x => x.Id);
                table.ForeignKey(
                    name: "FK_RoomClosures_Rooms_RoomId",
                    column: x => x.RoomId,
                    principalSchema: "aispa",
                    principalTable: "Rooms",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RoomClosures_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RoomCosts",
            schema: "aispa",
            columns: table => new
            {
                RoomId = table.Column<Guid>(type: "uuid", nullable: false),
                MonthlyCost = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                CleaningMaterialCost = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RoomCosts", x => x.RoomId);
                table.ForeignKey(
                    name: "FK_RoomCosts_Rooms_RoomId",
                    column: x => x.RoomId,
                    principalSchema: "aispa",
                    principalTable: "Rooms",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_RoomCosts_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RoomStartItems",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RoomId = table.Column<Guid>(type: "uuid", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                Text = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RoomStartItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_RoomStartItems_Rooms_RoomId",
                    column: x => x.RoomId,
                    principalSchema: "aispa",
                    principalTable: "Rooms",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RoomStartItems_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StoragePlaces",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                Description = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                Kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                RoomId = table.Column<Guid>(type: "uuid", nullable: true),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StoragePlaces", x => x.Id);
                table.ForeignKey(
                    name: "FK_StoragePlaces_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StoragePlaces_Rooms_RoomId",
                    column: x => x.RoomId,
                    principalSchema: "aispa",
                    principalTable: "Rooms",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StoragePlaces_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TreatmentRooms",
            schema: "aispa",
            columns: table => new
            {
                RoomsId = table.Column<Guid>(type: "uuid", nullable: false),
                TreatmentId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TreatmentRooms", x => new { x.RoomsId, x.TreatmentId });
                table.ForeignKey(
                    name: "FK_TreatmentRooms_Rooms_RoomsId",
                    column: x => x.RoomsId,
                    principalSchema: "aispa",
                    principalTable: "Rooms",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_TreatmentRooms_Treatments_TreatmentId",
                    column: x => x.TreatmentId,
                    principalSchema: "aispa",
                    principalTable: "Treatments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PurchaseOrderLines",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                ItemId = table.Column<Guid>(type: "uuid", nullable: false),
                Quantity = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                UnitCost = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                Received = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PurchaseOrderLines", x => x.Id);
                table.ForeignKey(
                    name: "FK_PurchaseOrderLines_PurchaseOrders_OrderId",
                    column: x => x.OrderId,
                    principalSchema: "aispa",
                    principalTable: "PurchaseOrders",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PurchaseOrderLines_StockItems_ItemId",
                    column: x => x.ItemId,
                    principalSchema: "aispa",
                    principalTable: "StockItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PurchaseOrderLines_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TreatmentExtras",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TreatmentId = table.Column<Guid>(type: "uuid", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Timing = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "OnArrival"),
                MinutesBeforeEnd = table.Column<int>(type: "integer", nullable: true),
                StockItemId = table.Column<Guid>(type: "uuid", nullable: true),
                Quantity = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TreatmentExtras", x => x.Id);
                table.ForeignKey(
                    name: "FK_TreatmentExtras_StockItems_StockItemId",
                    column: x => x.StockItemId,
                    principalSchema: "aispa",
                    principalTable: "StockItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TreatmentExtras_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TreatmentExtras_Treatments_TreatmentId",
                    column: x => x.TreatmentId,
                    principalSchema: "aispa",
                    principalTable: "Treatments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TreatmentMaterials",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TreatmentId = table.Column<Guid>(type: "uuid", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Quantity = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                Unit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                UnitCost = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                StockItemId = table.Column<Guid>(type: "uuid", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TreatmentMaterials", x => x.Id);
                table.ForeignKey(
                    name: "FK_TreatmentMaterials_StockItems_StockItemId",
                    column: x => x.StockItemId,
                    principalSchema: "aispa",
                    principalTable: "StockItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TreatmentMaterials_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TreatmentMaterials_Treatments_TreatmentId",
                    column: x => x.TreatmentId,
                    principalSchema: "aispa",
                    principalTable: "Treatments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TreatmentPreparationSteps",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TreatmentId = table.Column<Guid>(type: "uuid", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                Text = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                MinutesBefore = table.Column<int>(type: "integer", nullable: true),
                StockItemId = table.Column<Guid>(type: "uuid", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TreatmentPreparationSteps", x => x.Id);
                table.ForeignKey(
                    name: "FK_TreatmentPreparationSteps_StockItems_StockItemId",
                    column: x => x.StockItemId,
                    principalSchema: "aispa",
                    principalTable: "StockItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_TreatmentPreparationSteps_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TreatmentPreparationSteps_Treatments_TreatmentId",
                    column: x => x.TreatmentId,
                    principalSchema: "aispa",
                    principalTable: "Treatments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AppointmentDeposits",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AppointmentId = table.Column<Guid>(type: "uuid", nullable: false),
                Amount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                TaxCategory = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                TaxPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                RevenueAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                ReceiptId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SettledOnReceiptId = table.Column<Guid>(type: "uuid", nullable: true),
                VoidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AppointmentDeposits", x => x.Id);
                table.ForeignKey(
                    name: "FK_AppointmentDeposits_Appointments_AppointmentId",
                    column: x => x.AppointmentId,
                    principalSchema: "aispa",
                    principalTable: "Appointments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AppointmentDeposits_Receipts_ReceiptId",
                    column: x => x.ReceiptId,
                    principalSchema: "aispa",
                    principalTable: "Receipts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AppointmentDeposits_Receipts_SettledOnReceiptId",
                    column: x => x.SettledOnReceiptId,
                    principalSchema: "aispa",
                    principalTable: "Receipts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AppointmentDeposits_RevenueAccounts_RevenueAccountId",
                    column: x => x.RevenueAccountId,
                    principalSchema: "aispa",
                    principalTable: "RevenueAccounts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AppointmentDeposits_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "AppointmentEquipmentChecks",
            schema: "aispa",
            columns: table => new
            {
                AppointmentId = table.Column<Guid>(type: "uuid", nullable: false),
                CheckedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AppointmentEquipmentChecks", x => x.AppointmentId);
                table.ForeignKey(
                    name: "FK_AppointmentEquipmentChecks_Appointments_AppointmentId",
                    column: x => x.AppointmentId,
                    principalSchema: "aispa",
                    principalTable: "Appointments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AppointmentEquipmentChecks_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "AppointmentFollowUps",
            schema: "aispa",
            columns: table => new
            {
                AppointmentId = table.Column<Guid>(type: "uuid", nullable: false),
                Note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AppointmentFollowUps", x => x.AppointmentId);
                table.ForeignKey(
                    name: "FK_AppointmentFollowUps_Appointments_AppointmentId",
                    column: x => x.AppointmentId,
                    principalSchema: "aispa",
                    principalTable: "Appointments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AppointmentFollowUps_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ClosureNotices",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ClosureId = table.Column<Guid>(type: "uuid", nullable: false),
                AppointmentId = table.Column<Guid>(type: "uuid", nullable: true),
                WaitlistEntryId = table.Column<Guid>(type: "uuid", nullable: true),
                Language = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                Channel = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                State = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                Subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                Text = table.Column<string>(type: "character varying(2400)", maxLength: 2400, nullable: false),
                AiWritten = table.Column<bool>(type: "boolean", nullable: false),
                OfferedRebooking = table.Column<bool>(type: "boolean", nullable: false),
                RefundAmount = table.Column<decimal>(type: "numeric", nullable: true),
                RefundReceiptId = table.Column<Guid>(type: "uuid", nullable: true),
                RefundWay = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                RefundError = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                IsCorrection = table.Column<bool>(type: "boolean", nullable: false),
                SentByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                SentByName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ScheduledFor = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ClosureNotices", x => x.Id);
                table.ForeignKey(
                    name: "FK_ClosureNotices_Appointments_AppointmentId",
                    column: x => x.AppointmentId,
                    principalSchema: "aispa",
                    principalTable: "Appointments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ClosureNotices_Closures_ClosureId",
                    column: x => x.ClosureId,
                    principalSchema: "aispa",
                    principalTable: "Closures",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ClosureNotices_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RestoreFailures",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AppointmentId = table.Column<Guid>(type: "uuid", nullable: false),
                FailedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                DismissedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                DismissedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                DismissedByName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RestoreFailures", x => x.Id);
                table.ForeignKey(
                    name: "FK_RestoreFailures_Appointments_AppointmentId",
                    column: x => x.AppointmentId,
                    principalSchema: "aispa",
                    principalTable: "Appointments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_RestoreFailures_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RoomCareChecks",
            schema: "aispa",
            columns: table => new
            {
                AppointmentId = table.Column<Guid>(type: "uuid", nullable: false),
                RoomId = table.Column<Guid>(type: "uuid", nullable: false),
                CheckedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RoomCareChecks", x => x.AppointmentId);
                table.ForeignKey(
                    name: "FK_RoomCareChecks_Appointments_AppointmentId",
                    column: x => x.AppointmentId,
                    principalSchema: "aispa",
                    principalTable: "Appointments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_RoomCareChecks_Rooms_RoomId",
                    column: x => x.RoomId,
                    principalSchema: "aispa",
                    principalTable: "Rooms",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RoomCareChecks_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RoomCareRestockAnswers",
            schema: "aispa",
            columns: table => new
            {
                AppointmentId = table.Column<Guid>(type: "uuid", nullable: false),
                ItemId = table.Column<Guid>(type: "uuid", nullable: false),
                State = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RoomCareRestockAnswers", x => new { x.AppointmentId, x.ItemId });
                table.ForeignKey(
                    name: "FK_RoomCareRestockAnswers_Appointments_AppointmentId",
                    column: x => x.AppointmentId,
                    principalSchema: "aispa",
                    principalTable: "Appointments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_RoomCareRestockAnswers_StockItems_ItemId",
                    column: x => x.ItemId,
                    principalSchema: "aispa",
                    principalTable: "StockItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RoomCareRestockAnswers_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "BillLines",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                BillId = table.Column<Guid>(type: "uuid", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Description = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                Quantity = table.Column<int>(type: "integer", nullable: false),
                UnitPrice = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                Discount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                DiscountNote = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                DiscountApprovedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                PromotionId = table.Column<Guid>(type: "uuid", nullable: true),
                Amount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                PaidAmount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                TaxCategory = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                TaxPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                RevenueAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                AppointmentId = table.Column<Guid>(type: "uuid", nullable: true),
                TreatmentId = table.Column<Guid>(type: "uuid", nullable: true),
                ArticleId = table.Column<Guid>(type: "uuid", nullable: true),
                VoucherKind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                VoucherUnits = table.Column<int>(type: "integer", nullable: true),
                VoucherValidUntil = table.Column<DateOnly>(type: "date", nullable: true),
                AreaVisitId = table.Column<Guid>(type: "uuid", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BillLines", x => x.Id);
                table.ForeignKey(
                    name: "FK_BillLines_Appointments_AppointmentId",
                    column: x => x.AppointmentId,
                    principalSchema: "aispa",
                    principalTable: "Appointments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_BillLines_AreaVisits_AreaVisitId",
                    column: x => x.AreaVisitId,
                    principalSchema: "aispa",
                    principalTable: "AreaVisits",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_BillLines_Bills_BillId",
                    column: x => x.BillId,
                    principalSchema: "aispa",
                    principalTable: "Bills",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_BillLines_Promotions_PromotionId",
                    column: x => x.PromotionId,
                    principalSchema: "aispa",
                    principalTable: "Promotions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_BillLines_RevenueAccounts_RevenueAccountId",
                    column: x => x.RevenueAccountId,
                    principalSchema: "aispa",
                    principalTable: "RevenueAccounts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_BillLines_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ResourceBookings",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                ResourceId = table.Column<Guid>(type: "uuid", nullable: false),
                Slot = table.Column<int>(type: "integer", nullable: false),
                From = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                AppointmentId = table.Column<Guid>(type: "uuid", nullable: true),
                AreaVisitId = table.Column<Guid>(type: "uuid", nullable: true),
                Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ResourceBookings", x => x.Id);
                table.CheckConstraint("CK_ResourceBookings_Period", "\"From\" < \"Until\"");
                table.ForeignKey(
                    name: "FK_ResourceBookings_Appointments_AppointmentId",
                    column: x => x.AppointmentId,
                    principalSchema: "aispa",
                    principalTable: "Appointments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ResourceBookings_AreaVisits_AreaVisitId",
                    column: x => x.AreaVisitId,
                    principalSchema: "aispa",
                    principalTable: "AreaVisits",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ResourceBookings_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RoomStartChecks",
            schema: "aispa",
            columns: table => new
            {
                RoomId = table.Column<Guid>(type: "uuid", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                ItemId = table.Column<Guid>(type: "uuid", nullable: false),
                CheckedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RoomStartChecks", x => new { x.RoomId, x.Date, x.ItemId });
                table.ForeignKey(
                    name: "FK_RoomStartChecks_RoomStartItems_ItemId",
                    column: x => x.ItemId,
                    principalSchema: "aispa",
                    principalTable: "RoomStartItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RoomStartChecks_Rooms_RoomId",
                    column: x => x.RoomId,
                    principalSchema: "aispa",
                    principalTable: "Rooms",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RoomStartChecks_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StockCountSessions",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                StoragePlaceId = table.Column<Guid>(type: "uuid", nullable: false),
                StartedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SubmittedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StockCountSessions", x => x.Id);
                table.ForeignKey(
                    name: "FK_StockCountSessions_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StockCountSessions_StoragePlaces_StoragePlaceId",
                    column: x => x.StoragePlaceId,
                    principalSchema: "aispa",
                    principalTable: "StoragePlaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StockCountSessions_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StockMovements",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ItemId = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                StoragePlaceId = table.Column<Guid>(type: "uuid", nullable: false),
                TargetStoragePlaceId = table.Column<Guid>(type: "uuid", nullable: true),
                Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Quantity = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                UnitCost = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                Reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                AppointmentId = table.Column<Guid>(type: "uuid", nullable: true),
                ReceiptId = table.Column<Guid>(type: "uuid", nullable: true),
                PurchaseOrderId = table.Column<Guid>(type: "uuid", nullable: true),
                Batch = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                ExpiresOn = table.Column<DateOnly>(type: "date", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StockMovements", x => x.Id);
                table.ForeignKey(
                    name: "FK_StockMovements_Locations_LocationId",
                    column: x => x.LocationId,
                    principalSchema: "aispa",
                    principalTable: "Locations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StockMovements_PurchaseOrders_PurchaseOrderId",
                    column: x => x.PurchaseOrderId,
                    principalSchema: "aispa",
                    principalTable: "PurchaseOrders",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StockMovements_StockItems_ItemId",
                    column: x => x.ItemId,
                    principalSchema: "aispa",
                    principalTable: "StockItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StockMovements_StoragePlaces_StoragePlaceId",
                    column: x => x.StoragePlaceId,
                    principalSchema: "aispa",
                    principalTable: "StoragePlaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StockMovements_StoragePlaces_TargetStoragePlaceId",
                    column: x => x.TargetStoragePlaceId,
                    principalSchema: "aispa",
                    principalTable: "StoragePlaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StockMovements_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StoragePlaceMinimums",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                StoragePlaceId = table.Column<Guid>(type: "uuid", nullable: false),
                ItemId = table.Column<Guid>(type: "uuid", nullable: false),
                MinimumQuantity = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                MaximumQuantity = table.Column<decimal>(type: "numeric", nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StoragePlaceMinimums", x => x.Id);
                table.ForeignKey(
                    name: "FK_StoragePlaceMinimums_StockItems_ItemId",
                    column: x => x.ItemId,
                    principalSchema: "aispa",
                    principalTable: "StockItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StoragePlaceMinimums_StoragePlaces_StoragePlaceId",
                    column: x => x.StoragePlaceId,
                    principalSchema: "aispa",
                    principalTable: "StoragePlaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_StoragePlaceMinimums_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "AppointmentExtraChecks",
            schema: "aispa",
            columns: table => new
            {
                AppointmentId = table.Column<Guid>(type: "uuid", nullable: false),
                ExtraId = table.Column<Guid>(type: "uuid", nullable: false),
                CheckedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AppointmentExtraChecks", x => new { x.AppointmentId, x.ExtraId });
                table.ForeignKey(
                    name: "FK_AppointmentExtraChecks_Appointments_AppointmentId",
                    column: x => x.AppointmentId,
                    principalSchema: "aispa",
                    principalTable: "Appointments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AppointmentExtraChecks_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AppointmentExtraChecks_TreatmentExtras_ExtraId",
                    column: x => x.ExtraId,
                    principalSchema: "aispa",
                    principalTable: "TreatmentExtras",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AppointmentPreparationChecks",
            schema: "aispa",
            columns: table => new
            {
                AppointmentId = table.Column<Guid>(type: "uuid", nullable: false),
                StepId = table.Column<Guid>(type: "uuid", nullable: false),
                CheckedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AppointmentPreparationChecks", x => new { x.AppointmentId, x.StepId });
                table.ForeignKey(
                    name: "FK_AppointmentPreparationChecks_Appointments_AppointmentId",
                    column: x => x.AppointmentId,
                    principalSchema: "aispa",
                    principalTable: "Appointments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AppointmentPreparationChecks_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AppointmentPreparationChecks_TreatmentPreparationSteps_Step~",
                    column: x => x.StepId,
                    principalSchema: "aispa",
                    principalTable: "TreatmentPreparationSteps",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "StockCountLines",
            schema: "aispa",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                ItemId = table.Column<Guid>(type: "uuid", nullable: false),
                Counted = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                CountedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpectedAtClose = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: true),
                WasRecounted = table.Column<bool>(type: "boolean", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StockCountLines", x => x.Id);
                table.ForeignKey(
                    name: "FK_StockCountLines_StockCountSessions_SessionId",
                    column: x => x.SessionId,
                    principalSchema: "aispa",
                    principalTable: "StockCountSessions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_StockCountLines_StockItems_ItemId",
                    column: x => x.ItemId,
                    principalSchema: "aispa",
                    principalTable: "StockItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StockCountLines_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "aispa",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.InsertData(
            schema: "aispa",
            table: "RevenueAccounts",
            columns: new[] { "Id", "Code", "CostCenter", "Name", "TenantId" },
            values: new object[,]
            {
                { new Guid("0199f000-0000-7000-8000-000000003600"), "3600", null, "Mehrzweckgutscheine (nicht steuerbar)", null },
                { new Guid("0199f000-0000-7000-8000-000000004000"), "4000", null, "Erlöse Behandlungen", null },
                { new Guid("0199f000-0000-7000-8000-000000004100"), "4100", null, "Erlöse Produkte", null }
            });

        migrationBuilder.CreateIndex(
            name: "IX_AbsenceRequests_TenantId",
            schema: "aispa",
            table: "AbsenceRequests",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_AccountingSettings_TenantId",
            schema: "aispa",
            table: "AccountingSettings",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_AccountingSettings_TenantId_Country",
            schema: "aispa",
            table: "AccountingSettings",
            columns: new[] { "TenantId", "Country" },
            unique: true)
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_AiLimitSetting_TenantId",
            schema: "aispa",
            table: "AiLimitSetting",
            column: "TenantId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AiUsageDay_TenantId",
            schema: "aispa",
            table: "AiUsageDay",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_AiUsageDay_TenantId_Day_Task_Model",
            schema: "aispa",
            table: "AiUsageDay",
            columns: new[] { "TenantId", "Day", "Task", "Model" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AppointmentDeposits_AppointmentId",
            schema: "aispa",
            table: "AppointmentDeposits",
            column: "AppointmentId");

        migrationBuilder.CreateIndex(
            name: "IX_AppointmentDeposits_ReceiptId",
            schema: "aispa",
            table: "AppointmentDeposits",
            column: "ReceiptId");

        migrationBuilder.CreateIndex(
            name: "IX_AppointmentDeposits_RevenueAccountId",
            schema: "aispa",
            table: "AppointmentDeposits",
            column: "RevenueAccountId");

        migrationBuilder.CreateIndex(
            name: "IX_AppointmentDeposits_SettledOnReceiptId",
            schema: "aispa",
            table: "AppointmentDeposits",
            column: "SettledOnReceiptId");

        migrationBuilder.CreateIndex(
            name: "IX_AppointmentDeposits_TenantId",
            schema: "aispa",
            table: "AppointmentDeposits",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_AppointmentEquipmentChecks_TenantId",
            schema: "aispa",
            table: "AppointmentEquipmentChecks",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_AppointmentExtraChecks_ExtraId",
            schema: "aispa",
            table: "AppointmentExtraChecks",
            column: "ExtraId");

        migrationBuilder.CreateIndex(
            name: "IX_AppointmentExtraChecks_TenantId",
            schema: "aispa",
            table: "AppointmentExtraChecks",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_AppointmentFollowUps_TenantId",
            schema: "aispa",
            table: "AppointmentFollowUps",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_AppointmentPreparationChecks_StepId",
            schema: "aispa",
            table: "AppointmentPreparationChecks",
            column: "StepId");

        migrationBuilder.CreateIndex(
            name: "IX_AppointmentPreparationChecks_TenantId",
            schema: "aispa",
            table: "AppointmentPreparationChecks",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_AppointmentReminders_AppointmentId_Stage_AppointmentStart",
            schema: "aispa",
            table: "AppointmentReminders",
            columns: new[] { "AppointmentId", "Stage", "AppointmentStart" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AppointmentReminders_BundledWithId",
            schema: "aispa",
            table: "AppointmentReminders",
            column: "BundledWithId");

        migrationBuilder.CreateIndex(
            name: "IX_AppointmentReminders_TenantId",
            schema: "aispa",
            table: "AppointmentReminders",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_Appointments_CustomerId",
            schema: "aispa",
            table: "Appointments",
            column: "CustomerId");

        migrationBuilder.CreateIndex(
            name: "IX_Appointments_EmployeeId",
            schema: "aispa",
            table: "Appointments",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_Appointments_EquipmentId",
            schema: "aispa",
            table: "Appointments",
            column: "EquipmentId");

        migrationBuilder.CreateIndex(
            name: "IX_Appointments_GroupId",
            schema: "aispa",
            table: "Appointments",
            column: "GroupId");

        migrationBuilder.CreateIndex(
            name: "IX_Appointments_LocationId_Start",
            schema: "aispa",
            table: "Appointments",
            columns: new[] { "LocationId", "Start" });

        migrationBuilder.CreateIndex(
            name: "IX_Appointments_RoomId",
            schema: "aispa",
            table: "Appointments",
            column: "RoomId");

        migrationBuilder.CreateIndex(
            name: "IX_Appointments_SeriesId",
            schema: "aispa",
            table: "Appointments",
            column: "SeriesId");

        migrationBuilder.CreateIndex(
            name: "IX_Appointments_TenantId",
            schema: "aispa",
            table: "Appointments",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_Appointments_TreatmentId",
            schema: "aispa",
            table: "Appointments",
            column: "TreatmentId");

        migrationBuilder.CreateIndex(
            name: "IX_Appointments_VoucherId",
            schema: "aispa",
            table: "Appointments",
            column: "VoucherId");

        migrationBuilder.CreateIndex(
            name: "IX_AppointmentSeries_CustomerId",
            schema: "aispa",
            table: "AppointmentSeries",
            column: "CustomerId");

        migrationBuilder.CreateIndex(
            name: "IX_AppointmentSeries_EmployeeId",
            schema: "aispa",
            table: "AppointmentSeries",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_AppointmentSeries_LocationId",
            schema: "aispa",
            table: "AppointmentSeries",
            column: "LocationId");

        migrationBuilder.CreateIndex(
            name: "IX_AppointmentSeries_TenantId",
            schema: "aispa",
            table: "AppointmentSeries",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_AppointmentSeries_TreatmentId",
            schema: "aispa",
            table: "AppointmentSeries",
            column: "TreatmentId");

        migrationBuilder.CreateIndex(
            name: "IX_AreaVisits_CustomerId",
            schema: "aispa",
            table: "AreaVisits",
            column: "CustomerId");

        migrationBuilder.CreateIndex(
            name: "IX_AreaVisits_GroupId",
            schema: "aispa",
            table: "AreaVisits",
            column: "GroupId");

        migrationBuilder.CreateIndex(
            name: "IX_AreaVisits_LocationId_From",
            schema: "aispa",
            table: "AreaVisits",
            columns: new[] { "LocationId", "From" });

        migrationBuilder.CreateIndex(
            name: "IX_AreaVisits_RoomId",
            schema: "aispa",
            table: "AreaVisits",
            column: "RoomId");

        migrationBuilder.CreateIndex(
            name: "IX_AreaVisits_TenantId",
            schema: "aispa",
            table: "AreaVisits",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_Articles_RevenueAccountId",
            schema: "aispa",
            table: "Articles",
            column: "RevenueAccountId");

        migrationBuilder.CreateIndex(
            name: "IX_Articles_TenantId",
            schema: "aispa",
            table: "Articles",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetRoleClaims_RoleId",
            schema: "aispa",
            table: "AspNetRoleClaims",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "RoleNameIndex",
            schema: "aispa",
            table: "AspNetRoles",
            column: "NormalizedName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserClaims_UserId",
            schema: "aispa",
            table: "AspNetUserClaims",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserLogins_UserId",
            schema: "aispa",
            table: "AspNetUserLogins",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserPasskeys_UserId",
            schema: "aispa",
            table: "AspNetUserPasskeys",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserRoles_RoleId",
            schema: "aispa",
            table: "AspNetUserRoles",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "EmailIndex",
            schema: "aispa",
            table: "AspNetUsers",
            column: "NormalizedEmail");

        migrationBuilder.CreateIndex(
            name: "UserNameIndex",
            schema: "aispa",
            table: "AspNetUsers",
            column: "NormalizedUserName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_BillLines_AppointmentId",
            schema: "aispa",
            table: "BillLines",
            column: "AppointmentId",
            unique: true,
            filter: "\"AppointmentId\" IS NOT NULL AND \"Kind\" = 'Appointment'");

        migrationBuilder.CreateIndex(
            name: "IX_BillLines_AreaVisitId",
            schema: "aispa",
            table: "BillLines",
            column: "AreaVisitId",
            unique: true,
            filter: "\"AreaVisitId\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_BillLines_BillId",
            schema: "aispa",
            table: "BillLines",
            column: "BillId");

        migrationBuilder.CreateIndex(
            name: "IX_BillLines_PromotionId",
            schema: "aispa",
            table: "BillLines",
            column: "PromotionId");

        migrationBuilder.CreateIndex(
            name: "IX_BillLines_RevenueAccountId",
            schema: "aispa",
            table: "BillLines",
            column: "RevenueAccountId");

        migrationBuilder.CreateIndex(
            name: "IX_BillLines_TenantId",
            schema: "aispa",
            table: "BillLines",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_Bills_CustomerId",
            schema: "aispa",
            table: "Bills",
            column: "CustomerId");

        migrationBuilder.CreateIndex(
            name: "IX_Bills_RegisterId_Status",
            schema: "aispa",
            table: "Bills",
            columns: new[] { "RegisterId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_Bills_TenantId",
            schema: "aispa",
            table: "Bills",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_BriefingSummaries_LocationId_Date",
            schema: "aispa",
            table: "BriefingSummaries",
            columns: new[] { "LocationId", "Date" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_BriefingSummaries_TenantId",
            schema: "aispa",
            table: "BriefingSummaries",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_BusinessContactLocations_BusinessContactId_LocationId",
            schema: "aispa",
            table: "BusinessContactLocations",
            columns: new[] { "BusinessContactId", "LocationId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_BusinessContactLocations_LocationId",
            schema: "aispa",
            table: "BusinessContactLocations",
            column: "LocationId");

        migrationBuilder.CreateIndex(
            name: "IX_BusinessContactLocations_TenantId",
            schema: "aispa",
            table: "BusinessContactLocations",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_BusinessContacts_Category",
            schema: "aispa",
            table: "BusinessContacts",
            column: "Category");

        migrationBuilder.CreateIndex(
            name: "IX_BusinessContacts_TenantId",
            schema: "aispa",
            table: "BusinessContacts",
            column: "TenantId");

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

        migrationBuilder.CreateIndex(
            name: "IX_CalendarFeeds_LocationId",
            schema: "aispa",
            table: "CalendarFeeds",
            column: "LocationId");

        migrationBuilder.CreateIndex(
            name: "IX_CalendarFeeds_TenantId",
            schema: "aispa",
            table: "CalendarFeeds",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_CalendarFeeds_Token",
            schema: "aispa",
            table: "CalendarFeeds",
            column: "Token",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CalendarNotes_LocationId_Date",
            schema: "aispa",
            table: "CalendarNotes",
            columns: new[] { "LocationId", "Date" });

        migrationBuilder.CreateIndex(
            name: "IX_CalendarNotes_TenantId",
            schema: "aispa",
            table: "CalendarNotes",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_CalendarSubscriptionDecisions_SubscriptionId_Date",
            schema: "aispa",
            table: "CalendarSubscriptionDecisions",
            columns: new[] { "SubscriptionId", "Date" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CalendarSubscriptionDecisions_TenantId",
            schema: "aispa",
            table: "CalendarSubscriptionDecisions",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_CalendarSubscriptionEntries_SubscriptionId_From",
            schema: "aispa",
            table: "CalendarSubscriptionEntries",
            columns: new[] { "SubscriptionId", "From" });

        migrationBuilder.CreateIndex(
            name: "IX_CalendarSubscriptionEntries_TenantId",
            schema: "aispa",
            table: "CalendarSubscriptionEntries",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_CalendarSubscriptionHidden_SubscriptionId_UserId",
            schema: "aispa",
            table: "CalendarSubscriptionHidden",
            columns: new[] { "SubscriptionId", "UserId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CalendarSubscriptionHidden_TenantId",
            schema: "aispa",
            table: "CalendarSubscriptionHidden",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_CalendarSubscriptionNotices_Key",
            schema: "aispa",
            table: "CalendarSubscriptionNotices",
            column: "Key");

        migrationBuilder.CreateIndex(
            name: "IX_CalendarSubscriptionNotices_SubscriptionId",
            schema: "aispa",
            table: "CalendarSubscriptionNotices",
            column: "SubscriptionId");

        migrationBuilder.CreateIndex(
            name: "IX_CalendarSubscriptionNotices_TenantId",
            schema: "aispa",
            table: "CalendarSubscriptionNotices",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_CalendarSubscriptions_LocationId",
            schema: "aispa",
            table: "CalendarSubscriptions",
            column: "LocationId");

        migrationBuilder.CreateIndex(
            name: "IX_CalendarSubscriptions_NextCheckAt",
            schema: "aispa",
            table: "CalendarSubscriptions",
            column: "NextCheckAt");

        migrationBuilder.CreateIndex(
            name: "IX_CalendarSubscriptions_TenantId",
            schema: "aispa",
            table: "CalendarSubscriptions",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_CalendarSubscriptions_TenantId_Preset",
            schema: "aispa",
            table: "CalendarSubscriptions",
            columns: new[] { "TenantId", "Preset" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CardPayments_BillId",
            schema: "aispa",
            table: "CardPayments",
            column: "BillId");

        migrationBuilder.CreateIndex(
            name: "IX_CardPayments_ReceiptId",
            schema: "aispa",
            table: "CardPayments",
            column: "ReceiptId");

        migrationBuilder.CreateIndex(
            name: "IX_CardPayments_TenantId",
            schema: "aispa",
            table: "CardPayments",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_CardPayments_TerminalId_Status",
            schema: "aispa",
            table: "CardPayments",
            columns: new[] { "TerminalId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_CashMovements_RegisterId_At",
            schema: "aispa",
            table: "CashMovements",
            columns: new[] { "RegisterId", "At" });

        migrationBuilder.CreateIndex(
            name: "IX_CashMovements_TenantId",
            schema: "aispa",
            table: "CashMovements",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_CashRegisters_LocationId",
            schema: "aispa",
            table: "CashRegisters",
            column: "LocationId");

        migrationBuilder.CreateIndex(
            name: "IX_CashRegisters_TenantId",
            schema: "aispa",
            table: "CashRegisters",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_CashRegisters_TenantId_Code",
            schema: "aispa",
            table: "CashRegisters",
            columns: new[] { "TenantId", "Code" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CategoryRebookIntervals_TenantId",
            schema: "aispa",
            table: "CategoryRebookIntervals",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_CategoryRebookIntervals_TenantId_Category",
            schema: "aispa",
            table: "CategoryRebookIntervals",
            columns: new[] { "TenantId", "Category" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ChannelBookings_AppointmentId",
            schema: "aispa",
            table: "ChannelBookings",
            column: "AppointmentId");

        migrationBuilder.CreateIndex(
            name: "IX_ChannelBookings_TenantId",
            schema: "aispa",
            table: "ChannelBookings",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_ChannelBookings_TenantId_Channel_ExternalId",
            schema: "aispa",
            table: "ChannelBookings",
            columns: new[] { "TenantId", "Channel", "ExternalId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ChannelMappings_TenantId",
            schema: "aispa",
            table: "ChannelMappings",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_ChannelMappings_TenantId_Channel_Kind_NormalizedName",
            schema: "aispa",
            table: "ChannelMappings",
            columns: new[] { "TenantId", "Channel", "Kind", "NormalizedName" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ClaudeKeySetting_TenantId",
            schema: "aispa",
            table: "ClaudeKeySetting",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_ClosureNotices_AppointmentId",
            schema: "aispa",
            table: "ClosureNotices",
            column: "AppointmentId");

        migrationBuilder.CreateIndex(
            name: "IX_ClosureNotices_ClosureId_AppointmentId_IsCorrection",
            schema: "aispa",
            table: "ClosureNotices",
            columns: new[] { "ClosureId", "AppointmentId", "IsCorrection" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ClosureNotices_ClosureId_WaitlistEntryId",
            schema: "aispa",
            table: "ClosureNotices",
            columns: new[] { "ClosureId", "WaitlistEntryId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ClosureNotices_TenantId",
            schema: "aispa",
            table: "ClosureNotices",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_Closures_LocationId_FromDate_UntilDate",
            schema: "aispa",
            table: "Closures",
            columns: new[] { "LocationId", "FromDate", "UntilDate" });

        migrationBuilder.CreateIndex(
            name: "IX_Closures_TenantId",
            schema: "aispa",
            table: "Closures",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_CustomerEmails_CustomerId_NormalizedAddress",
            schema: "aispa",
            table: "CustomerEmails",
            columns: new[] { "CustomerId", "NormalizedAddress" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CustomerEmails_NormalizedAddress",
            schema: "aispa",
            table: "CustomerEmails",
            column: "NormalizedAddress");

        migrationBuilder.CreateIndex(
            name: "IX_CustomerEmails_TenantId",
            schema: "aispa",
            table: "CustomerEmails",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_CustomerFlagDismissals_CustomerId_Kind",
            schema: "aispa",
            table: "CustomerFlagDismissals",
            columns: new[] { "CustomerId", "Kind" });

        migrationBuilder.CreateIndex(
            name: "IX_CustomerFlagDismissals_TenantId",
            schema: "aispa",
            table: "CustomerFlagDismissals",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_CustomerFlags_CustomerId",
            schema: "aispa",
            table: "CustomerFlags",
            column: "CustomerId");

        migrationBuilder.CreateIndex(
            name: "IX_CustomerFlags_TenantId",
            schema: "aispa",
            table: "CustomerFlags",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_CustomerNameChanges_CustomerId",
            schema: "aispa",
            table: "CustomerNameChanges",
            column: "CustomerId");

        migrationBuilder.CreateIndex(
            name: "IX_CustomerNameChanges_TenantId",
            schema: "aispa",
            table: "CustomerNameChanges",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_CustomerPreferences_TenantId",
            schema: "aispa",
            table: "CustomerPreferences",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_Customers_Email",
            schema: "aispa",
            table: "Customers",
            column: "Email");

        migrationBuilder.CreateIndex(
            name: "IX_Customers_LastName_FirstName",
            schema: "aispa",
            table: "Customers",
            columns: new[] { "LastName", "FirstName" });

        migrationBuilder.CreateIndex(
            name: "IX_Customers_Phone",
            schema: "aispa",
            table: "Customers",
            column: "Phone");

        migrationBuilder.CreateIndex(
            name: "IX_Customers_TenantId",
            schema: "aispa",
            table: "Customers",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_DayClosings_RegisterId_Until",
            schema: "aispa",
            table: "DayClosings",
            columns: new[] { "RegisterId", "Until" });

        migrationBuilder.CreateIndex(
            name: "IX_DayClosings_TenantId",
            schema: "aispa",
            table: "DayClosings",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_DeviceSignInCodes_CodeHash",
            schema: "aispa",
            table: "DeviceSignInCodes",
            column: "CodeHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DeviceSignInCodes_TenantId",
            schema: "aispa",
            table: "DeviceSignInCodes",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_DeviceSignInCodes_UserId",
            schema: "aispa",
            table: "DeviceSignInCodes",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_DisplayDevices_LocationId",
            schema: "aispa",
            table: "DisplayDevices",
            column: "LocationId");

        migrationBuilder.CreateIndex(
            name: "IX_DisplayDevices_TenantId",
            schema: "aispa",
            table: "DisplayDevices",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_DisplayPairings_CodeHash",
            schema: "aispa",
            table: "DisplayPairings",
            column: "CodeHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DisplayPairings_SecretHash",
            schema: "aispa",
            table: "DisplayPairings",
            column: "SecretHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DutyTypes_TenantId",
            schema: "hr",
            table: "DutyTypes",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_DutyTypes_TenantId_Key",
            schema: "hr",
            table: "DutyTypes",
            columns: new[] { "TenantId", "Key" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeCosts_TenantId",
            schema: "aispa",
            table: "EmployeeCosts",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeLeaveEntitlements_EmployeeId_Year",
            schema: "aispa",
            table: "EmployeeLeaveEntitlements",
            columns: new[] { "EmployeeId", "Year" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeLeaveEntitlements_TenantId",
            schema: "aispa",
            table: "EmployeeLeaveEntitlements",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_EmployeePayrolls_TenantId",
            schema: "aispa",
            table: "EmployeePayrolls",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeQualifications_QualificationsId",
            schema: "aispa",
            table: "EmployeeQualifications",
            column: "QualificationsId");

        migrationBuilder.CreateIndex(
            name: "IX_Employees_TenantId",
            schema: "aispa",
            table: "Employees",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_Employees_UserId",
            schema: "aispa",
            table: "Employees",
            column: "UserId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeWorkingHours_EmployeeId",
            schema: "aispa",
            table: "EmployeeWorkingHours",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeWorkingHours_LocationId_Day",
            schema: "aispa",
            table: "EmployeeWorkingHours",
            columns: new[] { "LocationId", "Day" });

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeWorkingHours_TenantId",
            schema: "aispa",
            table: "EmployeeWorkingHours",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_Equipment_LocationId",
            schema: "aispa",
            table: "Equipment",
            column: "LocationId");

        migrationBuilder.CreateIndex(
            name: "IX_Equipment_TenantId",
            schema: "aispa",
            table: "Equipment",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_Exports_CreatedAt",
            schema: "aispa",
            table: "Exports",
            column: "CreatedAt");

        migrationBuilder.CreateIndex(
            name: "IX_Exports_TenantId",
            schema: "aispa",
            table: "Exports",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_FiscalCredential_TenantId",
            schema: "aispa",
            table: "FiscalCredential",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_HandbookEntries_TenantId",
            schema: "aispa",
            table: "HandbookEntries",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_HealthDataAccesses_CustomerId_At",
            schema: "aispa",
            table: "HealthDataAccesses",
            columns: new[] { "CustomerId", "At" });

        migrationBuilder.CreateIndex(
            name: "IX_HealthDataAccesses_TenantId",
            schema: "aispa",
            table: "HealthDataAccesses",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_HrEntries_EmployeeId",
            schema: "hr",
            table: "HrEntries",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_HrEntries_TenantId",
            schema: "hr",
            table: "HrEntries",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_Imports_CreatedAt",
            schema: "aispa",
            table: "Imports",
            column: "CreatedAt");

        migrationBuilder.CreateIndex(
            name: "IX_Imports_Kind_FileHash",
            schema: "aispa",
            table: "Imports",
            columns: new[] { "Kind", "FileHash" });

        migrationBuilder.CreateIndex(
            name: "IX_Imports_TenantId",
            schema: "aispa",
            table: "Imports",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_InboundMails_From_RepliedAt",
            schema: "aispa",
            table: "InboundMails",
            columns: new[] { "From", "RepliedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_InboundMails_MailboxId",
            schema: "aispa",
            table: "InboundMails",
            column: "MailboxId");

        migrationBuilder.CreateIndex(
            name: "IX_InboundMails_Status_ReceivedAt",
            schema: "aispa",
            table: "InboundMails",
            columns: new[] { "Status", "ReceivedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_InboundMails_TenantId",
            schema: "aispa",
            table: "InboundMails",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_InboundMails_TenantId_MessageId",
            schema: "aispa",
            table: "InboundMails",
            columns: new[] { "TenantId", "MessageId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_IntakeRoutes_Channel_Address",
            schema: "aispa",
            table: "IntakeRoutes",
            columns: new[] { "Channel", "Address" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_IntakeRoutes_TenantId",
            schema: "aispa",
            table: "IntakeRoutes",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_Invitations_Email",
            schema: "aispa",
            table: "Invitations",
            column: "Email");

        migrationBuilder.CreateIndex(
            name: "IX_Invitations_TenantId",
            schema: "aispa",
            table: "Invitations",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_Invitations_TokenHash",
            schema: "aispa",
            table: "Invitations",
            column: "TokenHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_LocationCostSettings_TenantId",
            schema: "aispa",
            table: "LocationCostSettings",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_LocationOnlineSettings_TenantId",
            schema: "aispa",
            table: "LocationOnlineSettings",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_LocationOpeningHours_LocationId",
            schema: "aispa",
            table: "LocationOpeningHours",
            column: "LocationId");

        migrationBuilder.CreateIndex(
            name: "IX_LocationOpeningHours_TenantId",
            schema: "aispa",
            table: "LocationOpeningHours",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_LocationReportSettings_TenantId",
            schema: "aispa",
            table: "LocationReportSettings",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_Locations_TenantId",
            schema: "aispa",
            table: "Locations",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_ManagementAnalyses_LocationId_From_Until",
            schema: "aispa",
            table: "ManagementAnalyses",
            columns: new[] { "LocationId", "From", "Until" });

        migrationBuilder.CreateIndex(
            name: "IX_ManagementAnalyses_TenantId",
            schema: "aispa",
            table: "ManagementAnalyses",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_ManagementSummaries_LocationId_From_Until_Amounts_FullCosts~",
            schema: "aispa",
            table: "ManagementSummaries",
            columns: new[] { "LocationId", "From", "Until", "Amounts", "FullCosts", "Compare" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ManagementSummaries_TenantId",
            schema: "aispa",
            table: "ManagementSummaries",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_MarketingConsents_CustomerId",
            schema: "aispa",
            table: "MarketingConsents",
            column: "CustomerId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_MarketingConsents_TenantId",
            schema: "aispa",
            table: "MarketingConsents",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_PaymentAccounts_ConnectAccountId",
            schema: "aispa",
            table: "PaymentAccounts",
            column: "ConnectAccountId");

        migrationBuilder.CreateIndex(
            name: "IX_PaymentAccounts_TenantId",
            schema: "aispa",
            table: "PaymentAccounts",
            column: "TenantId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PaymentTerminals_LocationId",
            schema: "aispa",
            table: "PaymentTerminals",
            column: "LocationId");

        migrationBuilder.CreateIndex(
            name: "IX_PaymentTerminals_TenantId",
            schema: "aispa",
            table: "PaymentTerminals",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_PayrollSettings_TenantId",
            schema: "aispa",
            table: "PayrollSettings",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_PromotionLocations_LocationId",
            schema: "aispa",
            table: "PromotionLocations",
            column: "LocationId");

        migrationBuilder.CreateIndex(
            name: "IX_PromotionLocations_PromotionId_LocationId",
            schema: "aispa",
            table: "PromotionLocations",
            columns: new[] { "PromotionId", "LocationId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PromotionLocations_TenantId",
            schema: "aispa",
            table: "PromotionLocations",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_Promotions_TenantId",
            schema: "aispa",
            table: "Promotions",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_Promotions_ValidFrom_ValidUntil",
            schema: "aispa",
            table: "Promotions",
            columns: new[] { "ValidFrom", "ValidUntil" });

        migrationBuilder.CreateIndex(
            name: "IX_PromotionTreatments_PromotionId_TreatmentId",
            schema: "aispa",
            table: "PromotionTreatments",
            columns: new[] { "PromotionId", "TreatmentId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PromotionTreatments_TenantId",
            schema: "aispa",
            table: "PromotionTreatments",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_PromotionTreatments_TreatmentId",
            schema: "aispa",
            table: "PromotionTreatments",
            column: "TreatmentId");

        migrationBuilder.CreateIndex(
            name: "IX_PurchaseOrderLines_ItemId",
            schema: "aispa",
            table: "PurchaseOrderLines",
            column: "ItemId");

        migrationBuilder.CreateIndex(
            name: "IX_PurchaseOrderLines_OrderId",
            schema: "aispa",
            table: "PurchaseOrderLines",
            column: "OrderId");

        migrationBuilder.CreateIndex(
            name: "IX_PurchaseOrderLines_TenantId",
            schema: "aispa",
            table: "PurchaseOrderLines",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_PurchaseOrders_LocationId_Status",
            schema: "aispa",
            table: "PurchaseOrders",
            columns: new[] { "LocationId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_PurchaseOrders_TenantId",
            schema: "aispa",
            table: "PurchaseOrders",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_PurchaseOrders_TenantId_Number",
            schema: "aispa",
            table: "PurchaseOrders",
            columns: new[] { "TenantId", "Number" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Qualifications_TenantId",
            schema: "aispa",
            table: "Qualifications",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_Qualifications_TenantId_Name",
            schema: "aispa",
            table: "Qualifications",
            columns: new[] { "TenantId", "Name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RebookReminders_AfterAppointmentId",
            schema: "aispa",
            table: "RebookReminders",
            column: "AfterAppointmentId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RebookReminders_CustomerId_CreatedAt",
            schema: "aispa",
            table: "RebookReminders",
            columns: new[] { "CustomerId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_RebookReminders_TenantId",
            schema: "aispa",
            table: "RebookReminders",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_RebookSettings_TenantId",
            schema: "aispa",
            table: "RebookSettings",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_ReceiptLine_AppointmentId",
            schema: "aispa",
            table: "ReceiptLine",
            column: "AppointmentId");

        migrationBuilder.CreateIndex(
            name: "IX_ReceiptLine_ReceiptId",
            schema: "aispa",
            table: "ReceiptLine",
            column: "ReceiptId");

        migrationBuilder.CreateIndex(
            name: "IX_ReceiptLine_RevenueAccountId",
            schema: "aispa",
            table: "ReceiptLine",
            column: "RevenueAccountId");

        migrationBuilder.CreateIndex(
            name: "IX_ReceiptLine_TenantId",
            schema: "aispa",
            table: "ReceiptLine",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_ReceiptPayment_ReceiptId",
            schema: "aispa",
            table: "ReceiptPayment",
            column: "ReceiptId");

        migrationBuilder.CreateIndex(
            name: "IX_ReceiptPayment_TenantId",
            schema: "aispa",
            table: "ReceiptPayment",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_ReceiptPayment_VoucherId",
            schema: "aispa",
            table: "ReceiptPayment",
            column: "VoucherId");

        migrationBuilder.CreateIndex(
            name: "IX_ReceiptRecipients_ReceiptId",
            schema: "aispa",
            table: "ReceiptRecipients",
            column: "ReceiptId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ReceiptRecipients_TenantId",
            schema: "aispa",
            table: "ReceiptRecipients",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_ReceiptRecipients_VatIdCheckId",
            schema: "aispa",
            table: "ReceiptRecipients",
            column: "VatIdCheckId");

        migrationBuilder.CreateIndex(
            name: "IX_Receipts_BillId",
            schema: "aispa",
            table: "Receipts",
            column: "BillId");

        migrationBuilder.CreateIndex(
            name: "IX_Receipts_RegisterId_IssuedAt",
            schema: "aispa",
            table: "Receipts",
            columns: new[] { "RegisterId", "IssuedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Receipts_RegisterId_Number",
            schema: "aispa",
            table: "Receipts",
            columns: new[] { "RegisterId", "Number" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Receipts_SubstituteId",
            schema: "aispa",
            table: "Receipts",
            column: "SubstituteId",
            unique: true,
            filter: "\"SubstituteId\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Receipts_TenantId",
            schema: "aispa",
            table: "Receipts",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_Receipts_TipEmployeeId",
            schema: "aispa",
            table: "Receipts",
            column: "TipEmployeeId",
            filter: "\"TipEmployeeId\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Receipts_VoidsReceiptId",
            schema: "aispa",
            table: "Receipts",
            column: "VoidsReceiptId",
            unique: true,
            filter: "\"VoidsReceiptId\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_RecentCustomers_TenantId",
            schema: "aispa",
            table: "RecentCustomers",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_RecentCustomers_UserId_CustomerId",
            schema: "aispa",
            table: "RecentCustomers",
            columns: new[] { "UserId", "CustomerId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RecentCustomers_UserId_OpenedAt",
            schema: "aispa",
            table: "RecentCustomers",
            columns: new[] { "UserId", "OpenedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_RegisterConfirmation_ReceiptId",
            schema: "aispa",
            table: "RegisterConfirmation",
            column: "ReceiptId");

        migrationBuilder.CreateIndex(
            name: "IX_RegisterConfirmation_TenantId",
            schema: "aispa",
            table: "RegisterConfirmation",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_ReminderSettings_TenantId",
            schema: "aispa",
            table: "ReminderSettings",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_ReportMailings_LocationId_Kind_From",
            schema: "aispa",
            table: "ReportMailings",
            columns: new[] { "LocationId", "Kind", "From" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ReportMailings_TenantId",
            schema: "aispa",
            table: "ReportMailings",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_ResourceBookings_AppointmentId",
            schema: "aispa",
            table: "ResourceBookings",
            column: "AppointmentId");

        migrationBuilder.CreateIndex(
            name: "IX_ResourceBookings_AreaVisitId",
            schema: "aispa",
            table: "ResourceBookings",
            column: "AreaVisitId");

        migrationBuilder.CreateIndex(
            name: "IX_ResourceBookings_ResourceId_From",
            schema: "aispa",
            table: "ResourceBookings",
            columns: new[] { "ResourceId", "From" });

        migrationBuilder.CreateIndex(
            name: "IX_ResourceBookings_TenantId",
            schema: "aispa",
            table: "ResourceBookings",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_RestoreFailures_AppointmentId",
            schema: "aispa",
            table: "RestoreFailures",
            column: "AppointmentId",
            unique: true,
            filter: "\"DismissedAt\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_RestoreFailures_TenantId",
            schema: "aispa",
            table: "RestoreFailures",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_RevenueAccounts_TenantId",
            schema: "aispa",
            table: "RevenueAccounts",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_RevenueAccounts_TenantId_Code",
            schema: "aispa",
            table: "RevenueAccounts",
            columns: new[] { "TenantId", "Code" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RoomApprovals_TenantId",
            schema: "aispa",
            table: "RoomApprovals",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_RoomCareChecks_RoomId",
            schema: "aispa",
            table: "RoomCareChecks",
            column: "RoomId");

        migrationBuilder.CreateIndex(
            name: "IX_RoomCareChecks_TenantId",
            schema: "aispa",
            table: "RoomCareChecks",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_RoomCareRestockAnswers_ItemId",
            schema: "aispa",
            table: "RoomCareRestockAnswers",
            column: "ItemId");

        migrationBuilder.CreateIndex(
            name: "IX_RoomCareRestockAnswers_TenantId",
            schema: "aispa",
            table: "RoomCareRestockAnswers",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_RoomClosures_RoomId_FromDate_UntilDate",
            schema: "aispa",
            table: "RoomClosures",
            columns: new[] { "RoomId", "FromDate", "UntilDate" });

        migrationBuilder.CreateIndex(
            name: "IX_RoomClosures_TenantId",
            schema: "aispa",
            table: "RoomClosures",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_RoomCosts_TenantId",
            schema: "aispa",
            table: "RoomCosts",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_Rooms_AdmissionArticleId",
            schema: "aispa",
            table: "Rooms",
            column: "AdmissionArticleId");

        migrationBuilder.CreateIndex(
            name: "IX_Rooms_LocationId",
            schema: "aispa",
            table: "Rooms",
            column: "LocationId");

        migrationBuilder.CreateIndex(
            name: "IX_Rooms_TenantId",
            schema: "aispa",
            table: "Rooms",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_RoomStartChecks_ItemId",
            schema: "aispa",
            table: "RoomStartChecks",
            column: "ItemId");

        migrationBuilder.CreateIndex(
            name: "IX_RoomStartChecks_TenantId",
            schema: "aispa",
            table: "RoomStartChecks",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_RoomStartItems_RoomId_Position",
            schema: "aispa",
            table: "RoomStartItems",
            columns: new[] { "RoomId", "Position" });

        migrationBuilder.CreateIndex(
            name: "IX_RoomStartItems_TenantId",
            schema: "aispa",
            table: "RoomStartItems",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_RosterDayEntries_LocationId",
            schema: "aispa",
            table: "RosterDayEntries",
            column: "LocationId");

        migrationBuilder.CreateIndex(
            name: "IX_RosterDayEntries_RosterDayId",
            schema: "aispa",
            table: "RosterDayEntries",
            column: "RosterDayId");

        migrationBuilder.CreateIndex(
            name: "IX_RosterDayEntries_TenantId",
            schema: "aispa",
            table: "RosterDayEntries",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_RosterDays_EmployeeId_Date",
            schema: "aispa",
            table: "RosterDays",
            columns: new[] { "EmployeeId", "Date" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RosterDays_TenantId",
            schema: "aispa",
            table: "RosterDays",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_RosterDraftEntry_LocationId",
            schema: "aispa",
            table: "RosterDraftEntry",
            column: "LocationId");

        migrationBuilder.CreateIndex(
            name: "IX_RosterDraftEntry_RosterDraftId",
            schema: "aispa",
            table: "RosterDraftEntry",
            column: "RosterDraftId");

        migrationBuilder.CreateIndex(
            name: "IX_RosterDraftEntry_TenantId",
            schema: "aispa",
            table: "RosterDraftEntry",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_RosterDrafts_EmployeeId_Date",
            schema: "aispa",
            table: "RosterDrafts",
            columns: new[] { "EmployeeId", "Date" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RosterDrafts_LocationId_Date",
            schema: "aispa",
            table: "RosterDrafts",
            columns: new[] { "LocationId", "Date" });

        migrationBuilder.CreateIndex(
            name: "IX_RosterDrafts_TenantId",
            schema: "aispa",
            table: "RosterDrafts",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_RosterPublications_LocationId_PublishedAt",
            schema: "aispa",
            table: "RosterPublications",
            columns: new[] { "LocationId", "PublishedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_RosterPublications_TenantId",
            schema: "aispa",
            table: "RosterPublications",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_SenderRules_TenantId",
            schema: "aispa",
            table: "SenderRules",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_SenderRules_TenantId_Pattern",
            schema: "aispa",
            table: "SenderRules",
            columns: new[] { "TenantId", "Pattern" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SentDocuments_Kind_TargetId",
            schema: "aispa",
            table: "SentDocuments",
            columns: new[] { "Kind", "TargetId" });

        migrationBuilder.CreateIndex(
            name: "IX_SentDocuments_TenantId",
            schema: "aispa",
            table: "SentDocuments",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_SharedDevices_LocationId",
            schema: "aispa",
            table: "SharedDevices",
            column: "LocationId");

        migrationBuilder.CreateIndex(
            name: "IX_SharedDevices_TenantId",
            schema: "aispa",
            table: "SharedDevices",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_SharedDevices_TokenHash",
            schema: "aispa",
            table: "SharedDevices",
            column: "TokenHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SpaMailboxes_LocationId",
            schema: "aispa",
            table: "SpaMailboxes",
            column: "LocationId");

        migrationBuilder.CreateIndex(
            name: "IX_SpaMailboxes_TenantId",
            schema: "aispa",
            table: "SpaMailboxes",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_SpaMailboxes_TenantId_Address",
            schema: "aispa",
            table: "SpaMailboxes",
            columns: new[] { "TenantId", "Address" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SpaMailboxes_TenantId_Name",
            schema: "aispa",
            table: "SpaMailboxes",
            columns: new[] { "TenantId", "Name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_StaffAccess_TenantId",
            schema: "aispa",
            table: "StaffAccess",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_StaffCertificates_EmployeeId",
            schema: "hr",
            table: "StaffCertificates",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_StaffCertificates_TenantId",
            schema: "hr",
            table: "StaffCertificates",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_StaffCertificateScans_TenantId",
            schema: "hr",
            table: "StaffCertificateScans",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_StaffDuties_DeputyId",
            schema: "hr",
            table: "StaffDuties",
            column: "DeputyId");

        migrationBuilder.CreateIndex(
            name: "IX_StaffDuties_DutyTypeId",
            schema: "hr",
            table: "StaffDuties",
            column: "DutyTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_StaffDuties_EmployeeId",
            schema: "hr",
            table: "StaffDuties",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_StaffDuties_TenantId",
            schema: "hr",
            table: "StaffDuties",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_StaffNotes_EmployeeId",
            schema: "hr",
            table: "StaffNotes",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_StaffNotes_TenantId",
            schema: "hr",
            table: "StaffNotes",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_StaffPins_TenantId",
            schema: "aispa",
            table: "StaffPins",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_StaffPowers_EmployeeId",
            schema: "hr",
            table: "StaffPowers",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_StaffPowers_Kind_EmployeeId",
            schema: "hr",
            table: "StaffPowers",
            columns: new[] { "Kind", "EmployeeId" });

        migrationBuilder.CreateIndex(
            name: "IX_StaffPowers_TenantId",
            schema: "hr",
            table: "StaffPowers",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_StaffRules_EmployeeId",
            schema: "hr",
            table: "StaffRules",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_StaffRules_TenantId",
            schema: "hr",
            table: "StaffRules",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_StockCodeCounter_TenantId",
            schema: "aispa",
            table: "StockCodeCounter",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_StockCodeCounter_TenantId_Kind",
            schema: "aispa",
            table: "StockCodeCounter",
            columns: new[] { "TenantId", "Kind" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_StockCountLines_ItemId",
            schema: "aispa",
            table: "StockCountLines",
            column: "ItemId");

        migrationBuilder.CreateIndex(
            name: "IX_StockCountLines_SessionId_ItemId",
            schema: "aispa",
            table: "StockCountLines",
            columns: new[] { "SessionId", "ItemId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_StockCountLines_TenantId",
            schema: "aispa",
            table: "StockCountLines",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_StockCountSessions_LocationId_Status",
            schema: "aispa",
            table: "StockCountSessions",
            columns: new[] { "LocationId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_StockCountSessions_StoragePlaceId_Running",
            schema: "aispa",
            table: "StockCountSessions",
            column: "StoragePlaceId",
            unique: true,
            filter: "\"Status\" IN ('Open', 'Submitted')");

        migrationBuilder.CreateIndex(
            name: "IX_StockCountSessions_TenantId",
            schema: "aispa",
            table: "StockCountSessions",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_StockItems_ArticleId",
            schema: "aispa",
            table: "StockItems",
            column: "ArticleId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_StockItems_SupplierId",
            schema: "aispa",
            table: "StockItems",
            column: "SupplierId");

        migrationBuilder.CreateIndex(
            name: "IX_StockItems_TenantId",
            schema: "aispa",
            table: "StockItems",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_StockItems_TenantId_Barcode",
            schema: "aispa",
            table: "StockItems",
            columns: new[] { "TenantId", "Barcode" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_AppointmentId",
            schema: "aispa",
            table: "StockMovements",
            column: "AppointmentId");

        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_ItemId_Batch",
            schema: "aispa",
            table: "StockMovements",
            columns: new[] { "ItemId", "Batch" },
            filter: "\"Batch\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_LocationId_At",
            schema: "aispa",
            table: "StockMovements",
            columns: new[] { "LocationId", "At" });

        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_LocationId_ItemId",
            schema: "aispa",
            table: "StockMovements",
            columns: new[] { "LocationId", "ItemId" });

        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_PurchaseOrderId",
            schema: "aispa",
            table: "StockMovements",
            column: "PurchaseOrderId");

        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_ReceiptId_ItemId_Batch_ExpiresOn",
            schema: "aispa",
            table: "StockMovements",
            columns: new[] { "ReceiptId", "ItemId", "Batch", "ExpiresOn" },
            unique: true,
            filter: "\"ReceiptId\" IS NOT NULL")
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_StoragePlaceId_ItemId",
            schema: "aispa",
            table: "StockMovements",
            columns: new[] { "StoragePlaceId", "ItemId" });

        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_TargetStoragePlaceId",
            schema: "aispa",
            table: "StockMovements",
            column: "TargetStoragePlaceId");

        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_TenantId",
            schema: "aispa",
            table: "StockMovements",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_StockSuppliers_TenantId",
            schema: "aispa",
            table: "StockSuppliers",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_StockSuppliers_TenantId_Name",
            schema: "aispa",
            table: "StockSuppliers",
            columns: new[] { "TenantId", "Name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_StoragePlaceMinimums_ItemId",
            schema: "aispa",
            table: "StoragePlaceMinimums",
            column: "ItemId");

        migrationBuilder.CreateIndex(
            name: "IX_StoragePlaceMinimums_StoragePlaceId_ItemId",
            schema: "aispa",
            table: "StoragePlaceMinimums",
            columns: new[] { "StoragePlaceId", "ItemId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_StoragePlaceMinimums_TenantId",
            schema: "aispa",
            table: "StoragePlaceMinimums",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_StoragePlaces_LocationId_Main",
            schema: "aispa",
            table: "StoragePlaces",
            column: "LocationId",
            unique: true,
            filter: "\"Kind\" = 'Main'");

        migrationBuilder.CreateIndex(
            name: "IX_StoragePlaces_LocationId_Position",
            schema: "aispa",
            table: "StoragePlaces",
            columns: new[] { "LocationId", "Position" });

        migrationBuilder.CreateIndex(
            name: "IX_StoragePlaces_RoomId",
            schema: "aispa",
            table: "StoragePlaces",
            column: "RoomId");

        migrationBuilder.CreateIndex(
            name: "IX_StoragePlaces_TenantId",
            schema: "aispa",
            table: "StoragePlaces",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_TestSignatureKey_TenantId",
            schema: "aispa",
            table: "TestSignatureKey",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_TestTseClientState_TenantId",
            schema: "aispa",
            table: "TestTseClientState",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_TestTseClientState_TenantId_ClientId",
            schema: "aispa",
            table: "TestTseClientState",
            columns: new[] { "TenantId", "ClientId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TestTseLog_ClientId_End",
            schema: "aispa",
            table: "TestTseLog",
            columns: new[] { "ClientId", "End" });

        migrationBuilder.CreateIndex(
            name: "IX_TestTseLog_TenantId",
            schema: "aispa",
            table: "TestTseLog",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_ThirdPartyVoucherIssuers_Other",
            schema: "aispa",
            table: "ThirdPartyVoucherIssuers",
            column: "TenantId",
            unique: true,
            filter: "\"IsOther\"");

        migrationBuilder.CreateIndex(
            name: "IX_ThirdPartyVoucherIssuers_TenantId",
            schema: "aispa",
            table: "ThirdPartyVoucherIssuers",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_ThirdPartyVoucherIssuers_TenantId_NormalizedName",
            schema: "aispa",
            table: "ThirdPartyVoucherIssuers",
            columns: new[] { "TenantId", "NormalizedName" },
            unique: true,
            filter: "\"IsActive\"");

        migrationBuilder.CreateIndex(
            name: "IX_TimeRecordChanges_TenantId",
            schema: "aispa",
            table: "TimeRecordChanges",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_TimeRecordChanges_TimeRecordId",
            schema: "aispa",
            table: "TimeRecordChanges",
            column: "TimeRecordId");

        migrationBuilder.CreateIndex(
            name: "IX_TimeRecords_EmployeeId_Start",
            schema: "aispa",
            table: "TimeRecords",
            columns: new[] { "EmployeeId", "Start" });

        migrationBuilder.CreateIndex(
            name: "IX_TimeRecords_LocationId_Start",
            schema: "aispa",
            table: "TimeRecords",
            columns: new[] { "LocationId", "Start" });

        migrationBuilder.CreateIndex(
            name: "IX_TimeRecords_Running",
            schema: "aispa",
            table: "TimeRecords",
            column: "EmployeeId",
            unique: true,
            filter: "\"End\" IS NULL AND NOT \"IsDeleted\"");

        migrationBuilder.CreateIndex(
            name: "IX_TimeRecords_TenantId",
            schema: "aispa",
            table: "TimeRecords",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentEquipment_TreatmentId",
            schema: "aispa",
            table: "TreatmentEquipment",
            column: "TreatmentId");

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentExtras_StockItemId",
            schema: "aispa",
            table: "TreatmentExtras",
            column: "StockItemId");

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentExtras_TenantId",
            schema: "aispa",
            table: "TreatmentExtras",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentExtras_TreatmentId_Position",
            schema: "aispa",
            table: "TreatmentExtras",
            columns: new[] { "TreatmentId", "Position" });

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentLocationPrices_LocationId",
            schema: "aispa",
            table: "TreatmentLocationPrices",
            column: "LocationId");

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentLocationPrices_TenantId",
            schema: "aispa",
            table: "TreatmentLocationPrices",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentMaterials_StockItemId",
            schema: "aispa",
            table: "TreatmentMaterials",
            column: "StockItemId");

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentMaterials_TenantId",
            schema: "aispa",
            table: "TreatmentMaterials",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentMaterials_TreatmentId_Position",
            schema: "aispa",
            table: "TreatmentMaterials",
            columns: new[] { "TreatmentId", "Position" });

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentPosSettings_RevenueAccountId",
            schema: "aispa",
            table: "TreatmentPosSettings",
            column: "RevenueAccountId");

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentPosSettings_TenantId",
            schema: "aispa",
            table: "TreatmentPosSettings",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentPreparationSteps_StockItemId",
            schema: "aispa",
            table: "TreatmentPreparationSteps",
            column: "StockItemId");

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentPreparationSteps_TenantId",
            schema: "aispa",
            table: "TreatmentPreparationSteps",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentPreparationSteps_TreatmentId_Position",
            schema: "aispa",
            table: "TreatmentPreparationSteps",
            columns: new[] { "TreatmentId", "Position" });

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentPriceRules_LocationId",
            schema: "aispa",
            table: "TreatmentPriceRules",
            column: "LocationId");

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentPriceRules_TenantId",
            schema: "aispa",
            table: "TreatmentPriceRules",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentPriceRules_TreatmentId",
            schema: "aispa",
            table: "TreatmentPriceRules",
            column: "TreatmentId");

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentQualifications_TreatmentId",
            schema: "aispa",
            table: "TreatmentQualifications",
            column: "TreatmentId");

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentRebookIntervals_TenantId",
            schema: "aispa",
            table: "TreatmentRebookIntervals",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentRebookIntervals_TreatmentId",
            schema: "aispa",
            table: "TreatmentRebookIntervals",
            column: "TreatmentId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentRecommendedArticles_ArticleId",
            schema: "aispa",
            table: "TreatmentRecommendedArticles",
            column: "ArticleId");

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentRecommendedArticles_TenantId",
            schema: "aispa",
            table: "TreatmentRecommendedArticles",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentRooms_TreatmentId",
            schema: "aispa",
            table: "TreatmentRooms",
            column: "TreatmentId");

        migrationBuilder.CreateIndex(
            name: "IX_Treatments_TenantId",
            schema: "aispa",
            table: "Treatments",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_TseExport_RegisterId_RequestedAt",
            schema: "aispa",
            table: "TseExport",
            columns: new[] { "RegisterId", "RequestedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_TseExport_TenantId",
            schema: "aispa",
            table: "TseExport",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_VatIdChecks_TenantId",
            schema: "aispa",
            table: "VatIdChecks",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_VatIdChecks_VatId_RequestedAt",
            schema: "aispa",
            table: "VatIdChecks",
            columns: new[] { "VatId", "RequestedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Vouchers_Code",
            schema: "aispa",
            table: "Vouchers",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Vouchers_CustomerId",
            schema: "aispa",
            table: "Vouchers",
            column: "CustomerId");

        migrationBuilder.CreateIndex(
            name: "IX_Vouchers_TenantId",
            schema: "aispa",
            table: "Vouchers",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_Vouchers_TreatmentId",
            schema: "aispa",
            table: "Vouchers",
            column: "TreatmentId");

        migrationBuilder.CreateIndex(
            name: "IX_WhatsAppAccounts_LocationId",
            schema: "aispa",
            table: "WhatsAppAccounts",
            column: "LocationId");

        migrationBuilder.CreateIndex(
            name: "IX_WhatsAppAccounts_PhoneNumber",
            schema: "aispa",
            table: "WhatsAppAccounts",
            column: "PhoneNumber",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WhatsAppAccounts_TenantId",
            schema: "aispa",
            table: "WhatsAppAccounts",
            column: "TenantId");

        DatabaseRules.Create(migrationBuilder);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        DatabaseRules.Drop(migrationBuilder);

        migrationBuilder.DropTable(
            name: "AbsenceRequests",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "AccountingSettings",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "AiLimitSetting",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "AiUsageDay",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "AppointmentDeposits",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "AppointmentEquipmentChecks",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "AppointmentExtraChecks",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "AppointmentFollowUps",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "AppointmentPreparationChecks",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "AppointmentReminders",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "AspNetRoleClaims",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "AspNetUserClaims",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "AspNetUserLogins",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "AspNetUserPasskeys",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "AspNetUserRoles",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "AspNetUserTokens",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "BillLines",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "BriefingSummaries",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "BusinessContactLocations",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "BusinessLogos",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "CalendarFeeds",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "CalendarNotes",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "CalendarSubscriptionDecisions",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "CalendarSubscriptionEntries",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "CalendarSubscriptionHidden",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "CalendarSubscriptionNotices",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "CardPayments",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "CashMovements",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "CategoryRebookIntervals",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "ChannelBookings",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "ChannelMappings",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "ClaudeKeySetting",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "ClosureNotices",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "CustomerEmails",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "CustomerFlagDismissals",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "CustomerFlags",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "CustomerNameChanges",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "CustomerPreferences",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "DayClosings",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "DeviceSignInCodes",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "DisplayDevices",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "DisplayPairings",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "EmployeeCosts",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "EmployeeLeaveEntitlements",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "EmployeePayrolls",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "EmployeeQualifications",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "EmployeeWorkingHours",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "Exports",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "FiscalCredential",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "HandbookEntries",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "HealthDataAccesses",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "HrEntries",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "Imports",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "InboundMails",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "IntakeRoutes",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "Invitations",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "LocationCostSettings",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "LocationOnlineSettings",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "LocationOpeningHours",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "LocationReportSettings",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "ManagementAnalyses",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "ManagementSummaries",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "MarketingConsents",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "PaymentAccounts",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "PayrollSettings",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "PromotionLocations",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "PromotionTreatments",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "PurchaseOrderLines",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "RebookReminders",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "RebookSettings",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "ReceiptLine",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "ReceiptPayment",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "ReceiptRecipients",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "RecentCustomers",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "RegisterConfirmation",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "ReminderSettings",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "ReportMailings",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "ResourceBookings",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "RestoreFailures",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "RoomApprovals",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "RoomCareChecks",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "RoomCareRestockAnswers",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "RoomClosures",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "RoomCosts",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "RoomStartChecks",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "RosterDayEntries",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "RosterDraftEntry",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "RosterPublications",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "SenderRules",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "SentDocuments",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "SharedDevices",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "StaffAccess",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "StaffCertificateScans",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "StaffDuties",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "StaffNotes",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "StaffPins",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "StaffPowers",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "StaffRules",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "StockCodeCounter",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "StockCountLines",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "StockMovements",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "StoragePlaceMinimums",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "TestSignatureKey",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "TestTseClientState",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "TestTseLog",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "ThirdPartyVoucherIssuers",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "TimeRecordChanges",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "TreatmentEquipment",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "TreatmentLocationPrices",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "TreatmentMaterials",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "TreatmentPosSettings",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "TreatmentPriceRules",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "TreatmentQualifications",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "TreatmentRebookIntervals",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "TreatmentRecommendedArticles",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "TreatmentRooms",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "TseExport",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "WhatsAppAccounts",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "TreatmentExtras",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "TreatmentPreparationSteps",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "AspNetRoles",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "BusinessContacts",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "CalendarSubscriptions",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "Bills",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "PaymentTerminals",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "Closures",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "SpaMailboxes",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "Promotions",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "VatIdChecks",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "Receipts",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "AreaVisits",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "Appointments",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "RoomStartItems",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "RosterDays",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "RosterDrafts",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "StaffCertificates",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "DutyTypes",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "AspNetUsers",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "StockCountSessions",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "PurchaseOrders",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "TimeRecords",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "Qualifications",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "StockItems",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "CashRegisters",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "AppointmentSeries",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "Equipment",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "Vouchers",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "StoragePlaces",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "StockSuppliers",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "Customers",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "Employees",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "Treatments",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "Rooms",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "Articles",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "Locations",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "RevenueAccounts",
            schema: "aispa");

        migrationBuilder.DropTable(
            name: "Tenants",
            schema: "aispa");

        migrationBuilder.AlterDatabase()
            .OldAnnotation("Npgsql:PostgresExtension:btree_gist", ",,");
    }
}
