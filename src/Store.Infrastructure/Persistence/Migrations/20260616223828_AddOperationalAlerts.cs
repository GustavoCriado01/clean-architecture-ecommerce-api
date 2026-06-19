using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Store.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOperationalAlerts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OperationalAlerts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    Severity = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Source = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    DedupKey = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    EntityType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    EntityId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    PaymentId = table.Column<Guid>(type: "uuid", nullable: true),
                    ShipmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    OperationalIssueId = table.Column<Guid>(type: "uuid", nullable: true),
                    JobName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ProviderName = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    OccurrenceCount = table.Column<int>(type: "integer", nullable: false),
                    FirstOccurredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastOccurredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AcknowledgedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AcknowledgedByAdminUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ResolvedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ResolvedByAdminUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    IgnoredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IgnoredByAdminUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ResolutionNote = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    LastError = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    MetadataJson = table.Column<string>(type: "text", nullable: true),
                    CorrelationId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperationalAlerts", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_CreatedAt",
                table: "OperationalAlerts",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_EntityType_EntityId",
                table: "OperationalAlerts",
                columns: new[] { "EntityType", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_JobName",
                table: "OperationalAlerts",
                column: "JobName");

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_LastOccurredAt",
                table: "OperationalAlerts",
                column: "LastOccurredAt");

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_OrderId",
                table: "OperationalAlerts",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_ProviderName",
                table: "OperationalAlerts",
                column: "ProviderName");

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_Severity",
                table: "OperationalAlerts",
                column: "Severity");

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_Source",
                table: "OperationalAlerts",
                column: "Source");

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_Status",
                table: "OperationalAlerts",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_Type",
                table: "OperationalAlerts",
                column: "Type");

            migrationBuilder.CreateIndex(
                name: "UX_OperationalAlerts_DedupKey_Active",
                table: "OperationalAlerts",
                column: "DedupKey",
                unique: true,
                filter: "\"Status\" IN (1, 2)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OperationalAlerts");
        }
    }
}
