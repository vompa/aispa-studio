using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AispaStudio.Api.Online.Migrations;

/// <inheritdoc />
public partial class _20261228004144_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "online");

        migrationBuilder.EnsureSchema(
            name: "health");

        migrationBuilder.CreateTable(
            name: "AccessLinks",
            schema: "online",
            columns: table => new
            {
                TokenHash = table.Column<byte[]>(type: "bytea", maxLength: 32, nullable: false),
                Purpose = table.Column<int>(type: "integer", nullable: false),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                AppointmentId = table.Column<Guid>(type: "uuid", nullable: true),
                WaitlistEntryId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AccessLinks", x => x.TokenHash);
            });

        migrationBuilder.CreateTable(
            name: "AnamnesisRecords",
            schema: "health",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                AppointmentId = table.Column<Guid>(type: "uuid", nullable: true),
                FormVersion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Channel = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                SubmittedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ConsentGivenAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Payload = table.Column<byte[]>(type: "bytea", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AnamnesisRecords", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AnamnesisScans",
            schema: "health",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                AppointmentId = table.Column<Guid>(type: "uuid", nullable: true),
                UploadedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UploadedBy = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                ContentType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Language = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                Image = table.Column<byte[]>(type: "bytea", nullable: false),
                ConsentConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Reader = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                Reading = table.Column<byte[]>(type: "bytea", nullable: true),
                ReadAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                RecordId = table.Column<Guid>(type: "uuid", nullable: true),
                ConfirmedBy = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AnamnesisScans", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "CardGuarantees",
            schema: "online",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AppointmentId = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                Email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                Language = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                FeePercent = table.Column<int>(type: "integer", nullable: false),
                FeeAmount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                AcceptedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                DeadlineHours = table.Column<int>(type: "integer", nullable: false),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                ReleaseAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ReminderSentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Provider = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Attempts = table.Column<int>(type: "integer", nullable: false),
                SessionReference = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                SetupUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                CardReference = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                ProviderCustomer = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                SavedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CardRemovedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ChargedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                ChargeReference = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                BillId = table.Column<Guid>(type: "uuid", nullable: true),
                ReceiptId = table.Column<Guid>(type: "uuid", nullable: true),
                ChargedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CardGuarantees", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "CustomerAccounts",
            schema: "online",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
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
                table.PrimaryKey("PK_CustomerAccounts", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Deposits",
            schema: "online",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AppointmentId = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                Email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                Language = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                Percent = table.Column<int>(type: "integer", nullable: false),
                Amount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                AcceptedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                DeadlineHours = table.Column<int>(type: "integer", nullable: false),
                RefundRequested = table.Column<bool>(type: "boolean", nullable: false),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                ReleaseAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ReminderSentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Provider = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Attempts = table.Column<int>(type: "integer", nullable: false),
                ProviderReference = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                PaymentUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                PaidAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                BillId = table.Column<Guid>(type: "uuid", nullable: true),
                ReceiptId = table.Column<Guid>(type: "uuid", nullable: true),
                ReceiptedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Deposits", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ExternalSignInTickets",
            schema: "online",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                NonceHash = table.Column<byte[]>(type: "bytea", maxLength: 32, nullable: false),
                AwaitsCode = table.Column<bool>(type: "boolean", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UsedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ExternalSignInTickets", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OnlineBookings",
            schema: "online",
            columns: table => new
            {
                AppointmentId = table.Column<Guid>(type: "uuid", nullable: false),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                CustomerAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                PrivacyAcceptedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                PrivacyNoticeVersion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Language = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                CancelledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OnlineBookings", x => x.AppointmentId);
            });

        migrationBuilder.CreateTable(
            name: "Refunds",
            schema: "online",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ReceiptId = table.Column<Guid>(type: "uuid", nullable: false),
                VoidReceiptId = table.Column<Guid>(type: "uuid", nullable: true),
                Source = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                SourceId = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                Provider = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                PaymentReference = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Amount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                Email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                Language = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                RequestedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Attempts = table.Column<int>(type: "integer", nullable: false),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                RefundReference = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                RefundedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Refunds", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "SignInCodes",
            schema: "online",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                NormalizedEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                SentTo = table.Column<string>(type: "text", nullable: false),
                CodeHash = table.Column<byte[]>(type: "bytea", maxLength: 32, nullable: false),
                Purpose = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                FailedAttempts = table.Column<int>(type: "integer", nullable: false),
                UsedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SignInCodes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "VoucherOrders",
            schema: "online",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TokenHash = table.Column<byte[]>(type: "bytea", maxLength: 32, nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                CustomerAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Amount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                TreatmentId = table.Column<Guid>(type: "uuid", nullable: true),
                BuyerEmail = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                RecipientName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Message = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                Language = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                PrivacyAcceptedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                PrivacyNoticeVersion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Provider = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ProviderReference = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                PaymentUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                PaidAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                BillId = table.Column<Guid>(type: "uuid", nullable: true),
                ReceiptId = table.Column<Guid>(type: "uuid", nullable: true),
                VoucherId = table.Column<Guid>(type: "uuid", nullable: true),
                IssuedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VoucherOrders", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "WaitlistEntries",
            schema: "online",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                CustomerAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                TreatmentId = table.Column<Guid>(type: "uuid", nullable: false),
                From = table.Column<DateOnly>(type: "date", nullable: false),
                Until = table.Column<DateOnly>(type: "date", nullable: false),
                DayPart = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Language = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                PrivacyAcceptedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                PrivacyNoticeVersion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                AppointmentId = table.Column<Guid>(type: "uuid", nullable: true),
                OfferCount = table.Column<int>(type: "integer", nullable: false),
                LastOfferedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastOfferedDate = table.Column<DateOnly>(type: "date", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WaitlistEntries", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "CustomerAccountClaims",
            schema: "online",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                ClaimType = table.Column<string>(type: "text", nullable: true),
                ClaimValue = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomerAccountClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_CustomerAccountClaims_CustomerAccounts_UserId",
                    column: x => x.UserId,
                    principalSchema: "online",
                    principalTable: "CustomerAccounts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CustomerAccountLogins",
            schema: "online",
            columns: table => new
            {
                LoginProvider = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ProviderKey = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ProviderDisplayName = table.Column<string>(type: "text", nullable: true),
                UserId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomerAccountLogins", x => new { x.LoginProvider, x.ProviderKey });
                table.ForeignKey(
                    name: "FK_CustomerAccountLogins_CustomerAccounts_UserId",
                    column: x => x.UserId,
                    principalSchema: "online",
                    principalTable: "CustomerAccounts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CustomerAccountPasskeys",
            schema: "online",
            columns: table => new
            {
                CredentialId = table.Column<byte[]>(type: "bytea", maxLength: 1024, nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Data = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomerAccountPasskeys", x => x.CredentialId);
                table.ForeignKey(
                    name: "FK_CustomerAccountPasskeys_CustomerAccounts_UserId",
                    column: x => x.UserId,
                    principalSchema: "online",
                    principalTable: "CustomerAccounts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CustomerAccountTokens",
            schema: "online",
            columns: table => new
            {
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                LoginProvider = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Value = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomerAccountTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                table.ForeignKey(
                    name: "FK_CustomerAccountTokens_CustomerAccounts_UserId",
                    column: x => x.UserId,
                    principalSchema: "online",
                    principalTable: "CustomerAccounts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AccessLinks_AppointmentId",
            schema: "online",
            table: "AccessLinks",
            column: "AppointmentId");

        migrationBuilder.CreateIndex(
            name: "IX_AccessLinks_ExpiresAt",
            schema: "online",
            table: "AccessLinks",
            column: "ExpiresAt");

        migrationBuilder.CreateIndex(
            name: "IX_AnamnesisRecords_CustomerId_SubmittedAt",
            schema: "health",
            table: "AnamnesisRecords",
            columns: new[] { "CustomerId", "SubmittedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_AnamnesisScans_CustomerId_Status",
            schema: "health",
            table: "AnamnesisScans",
            columns: new[] { "CustomerId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_CardGuarantees_AppointmentId",
            schema: "online",
            table: "CardGuarantees",
            column: "AppointmentId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CardGuarantees_ReceiptId",
            schema: "online",
            table: "CardGuarantees",
            column: "ReceiptId");

        migrationBuilder.CreateIndex(
            name: "IX_CustomerAccountClaims_UserId",
            schema: "online",
            table: "CustomerAccountClaims",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_CustomerAccountLogins_UserId",
            schema: "online",
            table: "CustomerAccountLogins",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_CustomerAccountPasskeys_UserId",
            schema: "online",
            table: "CustomerAccountPasskeys",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "EmailIndex",
            schema: "online",
            table: "CustomerAccounts",
            column: "NormalizedEmail");

        migrationBuilder.CreateIndex(
            name: "IX_CustomerAccounts_CustomerId",
            schema: "online",
            table: "CustomerAccounts",
            column: "CustomerId");

        migrationBuilder.CreateIndex(
            name: "UserNameIndex",
            schema: "online",
            table: "CustomerAccounts",
            column: "NormalizedUserName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Deposits_AppointmentId",
            schema: "online",
            table: "Deposits",
            column: "AppointmentId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Deposits_ReceiptId",
            schema: "online",
            table: "Deposits",
            column: "ReceiptId");

        migrationBuilder.CreateIndex(
            name: "IX_Deposits_Status_ReleaseAt",
            schema: "online",
            table: "Deposits",
            columns: new[] { "Status", "ReleaseAt" });

        migrationBuilder.CreateIndex(
            name: "IX_ExternalSignInTickets_NonceHash",
            schema: "online",
            table: "ExternalSignInTickets",
            column: "NonceHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OnlineBookings_CustomerId",
            schema: "online",
            table: "OnlineBookings",
            column: "CustomerId");

        migrationBuilder.CreateIndex(
            name: "IX_Refunds_ReceiptId",
            schema: "online",
            table: "Refunds",
            column: "ReceiptId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SignInCodes_NormalizedEmail_CreatedAt",
            schema: "online",
            table: "SignInCodes",
            columns: new[] { "NormalizedEmail", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_VoucherOrders_LocationId_Status",
            schema: "online",
            table: "VoucherOrders",
            columns: new[] { "LocationId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_VoucherOrders_ReceiptId",
            schema: "online",
            table: "VoucherOrders",
            column: "ReceiptId");

        migrationBuilder.CreateIndex(
            name: "IX_VoucherOrders_TokenHash",
            schema: "online",
            table: "VoucherOrders",
            column: "TokenHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WaitlistEntries_CustomerId_Status",
            schema: "online",
            table: "WaitlistEntries",
            columns: new[] { "CustomerId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_WaitlistEntries_LocationId_Status_From",
            schema: "online",
            table: "WaitlistEntries",
            columns: new[] { "LocationId", "Status", "From" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AccessLinks",
            schema: "online");

        migrationBuilder.DropTable(
            name: "AnamnesisRecords",
            schema: "health");

        migrationBuilder.DropTable(
            name: "AnamnesisScans",
            schema: "health");

        migrationBuilder.DropTable(
            name: "CardGuarantees",
            schema: "online");

        migrationBuilder.DropTable(
            name: "CustomerAccountClaims",
            schema: "online");

        migrationBuilder.DropTable(
            name: "CustomerAccountLogins",
            schema: "online");

        migrationBuilder.DropTable(
            name: "CustomerAccountPasskeys",
            schema: "online");

        migrationBuilder.DropTable(
            name: "CustomerAccountTokens",
            schema: "online");

        migrationBuilder.DropTable(
            name: "Deposits",
            schema: "online");

        migrationBuilder.DropTable(
            name: "ExternalSignInTickets",
            schema: "online");

        migrationBuilder.DropTable(
            name: "OnlineBookings",
            schema: "online");

        migrationBuilder.DropTable(
            name: "Refunds",
            schema: "online");

        migrationBuilder.DropTable(
            name: "SignInCodes",
            schema: "online");

        migrationBuilder.DropTable(
            name: "VoucherOrders",
            schema: "online");

        migrationBuilder.DropTable(
            name: "WaitlistEntries",
            schema: "online");

        migrationBuilder.DropTable(
            name: "CustomerAccounts",
            schema: "online");
    }
}
