using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Store.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFinancialReconciliation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FinancialReconciliationRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    PeriodStart = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PeriodEnd = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    TriggeredBy = table.Column<int>(type: "integer", nullable: false),
                    StartedByAdminUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    StartedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    FinishedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TotalInternalGross_Amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    TotalInternalGross_Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    TotalProviderGross_Amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    TotalProviderGross_Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    TotalProviderNet_Amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    TotalProviderNet_Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    TotalProviderFees_Amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    TotalProviderFees_Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    TotalRefunded_Amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    TotalRefunded_Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    TotalChargeback_Amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    TotalChargeback_Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    GrossDifference_Amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    GrossDifference_Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    NetDifference_Amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    NetDifference_Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    TotalOrders = table.Column<int>(type: "integer", nullable: false),
                    TotalPayments = table.Column<int>(type: "integer", nullable: false),
                    TotalMatched = table.Column<int>(type: "integer", nullable: false),
                    TotalDivergent = table.Column<int>(type: "integer", nullable: false),
                    TotalMissingInProvider = table.Column<int>(type: "integer", nullable: false),
                    TotalMissingInternally = table.Column<int>(type: "integer", nullable: false),
                    FailureReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    MetadataJson = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinancialReconciliationRuns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FinancialReconciliationItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RunId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    PaymentId = table.Column<Guid>(type: "uuid", nullable: true),
                    Provider = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ExternalPaymentId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ExternalOrderReference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Internal_Amount = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    Internal_Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    ProviderGross_Amount = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    ProviderGross_Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    ProviderNet_Amount = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    ProviderNet_Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    ProviderFee_Amount = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    ProviderFee_Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    ProviderRefund_Amount = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    ProviderRefund_Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    Chargeback_Amount = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    Chargeback_Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    Difference_Amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    Difference_Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    InternalStatus = table.Column<int>(type: "integer", nullable: true),
                    ProviderStatus = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    PaymentMethod = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    DivergenceType = table.Column<int>(type: "integer", nullable: false),
                    Severity = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    ReviewedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReviewedByAdminUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReviewNote = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    MetadataJson = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinancialReconciliationItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FinancialReconciliationItems_FinancialReconciliationRuns_Ru~",
                        column: x => x.RunId,
                        principalTable: "FinancialReconciliationRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationItems_DivergenceType",
                table: "FinancialReconciliationItems",
                column: "DivergenceType");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationItems_ExternalPaymentId",
                table: "FinancialReconciliationItems",
                column: "ExternalPaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationItems_OrderId",
                table: "FinancialReconciliationItems",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationItems_PaymentId",
                table: "FinancialReconciliationItems",
                column: "PaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationItems_RunId",
                table: "FinancialReconciliationItems",
                column: "RunId");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationItems_Severity",
                table: "FinancialReconciliationItems",
                column: "Severity");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationItems_Status",
                table: "FinancialReconciliationItems",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "UX_FinReconItems_Run_External",
                table: "FinancialReconciliationItems",
                columns: new[] { "RunId", "ExternalPaymentId" },
                unique: true,
                filter: "\"ExternalPaymentId\" IS NOT NULL AND \"PaymentId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "UX_FinReconItems_Run_Payment",
                table: "FinancialReconciliationItems",
                columns: new[] { "RunId", "PaymentId" },
                unique: true,
                filter: "\"PaymentId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationRuns_CreatedAt",
                table: "FinancialReconciliationRuns",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationRuns_PeriodEnd",
                table: "FinancialReconciliationRuns",
                column: "PeriodEnd");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationRuns_PeriodStart",
                table: "FinancialReconciliationRuns",
                column: "PeriodStart");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationRuns_Provider",
                table: "FinancialReconciliationRuns",
                column: "Provider");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReconciliationRuns_Status",
                table: "FinancialReconciliationRuns",
                column: "Status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FinancialReconciliationItems");

            migrationBuilder.DropTable(
                name: "FinancialReconciliationRuns");
        }
    }
}
