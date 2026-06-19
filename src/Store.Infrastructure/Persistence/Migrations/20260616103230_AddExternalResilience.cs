using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Store.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddExternalResilience : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReconciliationReason",
                table: "Payments",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReconciliationRequestedAt",
                table: "Payments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresReconciliation",
                table: "Payments",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ShippingSnapshot_Message",
                table: "Orders",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ShippingSnapshot_Source",
                table: "Orders",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "DedupeKey",
                table: "EmailLogs",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Payments_RequiresReconciliation",
                table: "Payments",
                column: "RequiresReconciliation");

            migrationBuilder.CreateIndex(
                name: "IX_EmailLogs_DedupeKey",
                table: "EmailLogs",
                column: "DedupeKey");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Payments_RequiresReconciliation",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_EmailLogs_DedupeKey",
                table: "EmailLogs");

            migrationBuilder.DropColumn(
                name: "ReconciliationReason",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "ReconciliationRequestedAt",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "RequiresReconciliation",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "ShippingSnapshot_Message",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ShippingSnapshot_Source",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DedupeKey",
                table: "EmailLogs");
        }
    }
}
