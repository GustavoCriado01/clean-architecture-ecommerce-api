using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Store.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDataPrivacy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AnonymizationReason",
                table: "Customers",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AnonymizedAt",
                table: "Customers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletionRequestedAt",
                table: "Customers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsAnonymized",
                table: "Customers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "MarketingConsentAcceptedAt",
                table: "Customers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PrivacyPolicyAcceptedAt",
                table: "Customers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PrivacyPolicyVersion",
                table: "Customers",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "TermsAcceptedAt",
                table: "Customers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TermsVersion",
                table: "Customers",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DataPrivacyRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    RequestedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RequestedByCustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProcessedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ProcessedByAdminUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    RejectionReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    CustomerNameSnapshot = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CustomerEmailSnapshot = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    MetadataJson = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DataPrivacyRequests", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Customers_IsAnonymized",
                table: "Customers",
                column: "IsAnonymized");

            migrationBuilder.CreateIndex(
                name: "IX_DataPrivacyRequests_CreatedAt",
                table: "DataPrivacyRequests",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_DataPrivacyRequests_Status",
                table: "DataPrivacyRequests",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_DataPrivacyRequests_Type",
                table: "DataPrivacyRequests",
                column: "Type");

            migrationBuilder.CreateIndex(
                name: "UX_DataPrivacyRequests_Customer_Pending",
                table: "DataPrivacyRequests",
                column: "CustomerId",
                unique: true,
                filter: "\"Status\" = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DataPrivacyRequests");

            migrationBuilder.DropIndex(
                name: "IX_Customers_IsAnonymized",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "AnonymizationReason",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "AnonymizedAt",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "DeletionRequestedAt",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "IsAnonymized",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "MarketingConsentAcceptedAt",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "PrivacyPolicyAcceptedAt",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "PrivacyPolicyVersion",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "TermsAcceptedAt",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "TermsVersion",
                table: "Customers");
        }
    }
}
