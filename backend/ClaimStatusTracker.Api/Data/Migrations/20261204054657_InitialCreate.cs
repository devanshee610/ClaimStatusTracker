using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ClaimStatusTracker.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Claims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ClaimNumber = table.Column<string>(type: "TEXT", nullable: false),
                    CustomerName = table.Column<string>(type: "TEXT", nullable: false),
                    Email = table.Column<string>(type: "TEXT", nullable: true),
                    Phone = table.Column<string>(type: "TEXT", nullable: true),
                    EmailOptIn = table.Column<bool>(type: "INTEGER", nullable: false),
                    SmsOptIn = table.Column<bool>(type: "INTEGER", nullable: false),
                    Status = table.Column<string>(type: "TEXT", nullable: false),
                    Version = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedBy = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Claims", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StatusHistories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ClaimId = table.Column<int>(type: "INTEGER", nullable: false),
                    FromStatus = table.Column<string>(type: "TEXT", nullable: true),
                    ToStatus = table.Column<string>(type: "TEXT", nullable: false),
                    ChangedBy = table.Column<string>(type: "TEXT", nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", nullable: true),
                    ClaimVersion = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StatusHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StatusHistories_Claims_ClaimId",
                        column: x => x.ClaimId,
                        principalTable: "Claims",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Notifications",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ClaimId = table.Column<int>(type: "INTEGER", nullable: false),
                    StatusHistoryId = table.Column<int>(type: "INTEGER", nullable: false),
                    Channel = table.Column<string>(type: "TEXT", nullable: false),
                    Recipient = table.Column<string>(type: "TEXT", nullable: true),
                    TemplateName = table.Column<string>(type: "TEXT", nullable: false),
                    PayloadJson = table.Column<string>(type: "TEXT", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "TEXT", nullable: false),
                    Status = table.Column<string>(type: "TEXT", nullable: false),
                    AttemptCount = table.Column<int>(type: "INTEGER", nullable: false),
                    NextAttemptAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    LastAttemptAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LastError = table.Column<string>(type: "TEXT", nullable: true),
                    FailureReason = table.Column<string>(type: "TEXT", nullable: true),
                    VendorMessageId = table.Column<string>(type: "TEXT", nullable: true),
                    SentAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Notifications_Claims_ClaimId",
                        column: x => x.ClaimId,
                        principalTable: "Claims",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Notifications_StatusHistories_StatusHistoryId",
                        column: x => x.StatusHistoryId,
                        principalTable: "StatusHistories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "Claims",
                columns: new[] { "Id", "ClaimNumber", "CreatedAt", "CustomerName", "Email", "EmailOptIn", "Phone", "SmsOptIn", "Status", "UpdatedAt", "UpdatedBy", "Version" },
                values: new object[,]
                {
                    { 1, "CLM-1001", new DateTime(2026, 12, 1, 9, 0, 0, 0, DateTimeKind.Utc), "Priya N.", "priya.n@example.com", true, "+61400000001", true, "Lodged", new DateTime(2026, 12, 1, 9, 0, 0, 0, DateTimeKind.Utc), "system", 1 },
                    { 2, "CLM-1002", new DateTime(2026, 12, 1, 9, 30, 0, 0, DateTimeKind.Utc), "Marcus T.", "marcus.t@example.com", true, null, false, "UnderAssessment", new DateTime(2026, 12, 2, 10, 0, 0, 0, DateTimeKind.Utc), "adj.sarah", 2 },
                    { 3, "CLM-1003", new DateTime(2026, 12, 1, 10, 0, 0, 0, DateTimeKind.Utc), "Elena R.", "elena.r@", true, null, false, "AwaitingDocuments", new DateTime(2026, 12, 2, 14, 0, 0, 0, DateTimeKind.Utc), "adj.raj", 3 }
                });

            migrationBuilder.InsertData(
                table: "StatusHistories",
                columns: new[] { "Id", "ChangedAt", "ChangedBy", "ClaimId", "ClaimVersion", "FromStatus", "Reason", "ToStatus" },
                values: new object[,]
                {
                    { 1, new DateTime(2026, 12, 1, 9, 0, 0, 0, DateTimeKind.Utc), "system", 1, 1, null, null, "Lodged" },
                    { 2, new DateTime(2026, 12, 1, 9, 30, 0, 0, DateTimeKind.Utc), "system", 2, 1, null, null, "Lodged" },
                    { 3, new DateTime(2026, 12, 2, 10, 0, 0, 0, DateTimeKind.Utc), "adj.sarah", 2, 2, "Lodged", null, "UnderAssessment" },
                    { 4, new DateTime(2026, 12, 1, 10, 0, 0, 0, DateTimeKind.Utc), "system", 3, 1, null, null, "Lodged" },
                    { 5, new DateTime(2026, 12, 2, 9, 0, 0, 0, DateTimeKind.Utc), "adj.raj", 3, 2, "Lodged", null, "UnderAssessment" },
                    { 6, new DateTime(2026, 12, 2, 14, 0, 0, 0, DateTimeKind.Utc), "adj.raj", 3, 3, "UnderAssessment", "Please send photos of the damage and a repair estimate.", "AwaitingDocuments" }
                });

            migrationBuilder.InsertData(
                table: "Notifications",
                columns: new[] { "Id", "AttemptCount", "Channel", "ClaimId", "CreatedAt", "FailureReason", "IdempotencyKey", "LastAttemptAt", "LastError", "NextAttemptAt", "PayloadJson", "Recipient", "SentAt", "Status", "StatusHistoryId", "TemplateName", "VendorMessageId" },
                values: new object[] { 1, 0, "None", 3, new DateTime(2026, 12, 2, 14, 0, 0, 0, DateTimeKind.Utc), "NoValidContact", "CLM-1003-v3-None", null, "Customer has no valid email or phone on file. Contact the customer by another channel.", new DateTime(2026, 12, 2, 14, 0, 0, 0, DateTimeKind.Utc), "{\"documentsNeeded\":\"Please send photos of the damage and a repair estimate.\"}", null, null, "Failed", 6, "claim-awaiting-documents", null });

            migrationBuilder.CreateIndex(
                name: "IX_Claims_ClaimNumber",
                table: "Claims",
                column: "ClaimNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_ClaimId",
                table: "Notifications",
                column: "ClaimId");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_IdempotencyKey",
                table: "Notifications",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_Status_NextAttemptAt",
                table: "Notifications",
                columns: new[] { "Status", "NextAttemptAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_StatusHistoryId",
                table: "Notifications",
                column: "StatusHistoryId");

            migrationBuilder.CreateIndex(
                name: "IX_StatusHistories_ClaimId_ChangedAt",
                table: "StatusHistories",
                columns: new[] { "ClaimId", "ChangedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Notifications");

            migrationBuilder.DropTable(
                name: "StatusHistories");

            migrationBuilder.DropTable(
                name: "Claims");
        }
    }
}
