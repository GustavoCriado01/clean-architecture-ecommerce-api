using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Store.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderInvoices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OrderInvoices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    InvoiceNumber = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    InvoiceKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    InvoiceFileUrl = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    InvoiceStorageKey = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    InvoiceXmlUrl = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    InvoiceXmlStorageKey = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    IsCancelled = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CancelledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UploadedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderInvoices", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrderInvoices_CreatedAt",
                table: "OrderInvoices",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_OrderInvoices_InvoiceNumber",
                table: "OrderInvoices",
                column: "InvoiceNumber");

            migrationBuilder.CreateIndex(
                name: "IX_OrderInvoices_OrderId",
                table: "OrderInvoices",
                column: "OrderId",
                unique: true,
                filter: "\"IsDeleted\" = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrderInvoices");
        }
    }
}
