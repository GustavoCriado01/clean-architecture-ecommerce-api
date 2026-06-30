using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Store.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStorefrontIdentityContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AnnouncementEnabled",
                table: "StoreSettings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "AnnouncementText",
                table: "StoreSettings",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaxInterestFreeInstallments",
                table: "StoreSettings",
                type: "integer",
                nullable: false,
                defaultValue: 10);

            migrationBuilder.AddColumn<int>(
                name: "PixDiscountPercent",
                table: "StoreSettings",
                type: "integer",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<bool>(
                name: "ShowPixPrice",
                table: "StoreSettings",
                type: "boolean",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AnnouncementEnabled",
                table: "StoreSettings");

            migrationBuilder.DropColumn(
                name: "AnnouncementText",
                table: "StoreSettings");

            migrationBuilder.DropColumn(
                name: "MaxInterestFreeInstallments",
                table: "StoreSettings");

            migrationBuilder.DropColumn(
                name: "PixDiscountPercent",
                table: "StoreSettings");

            migrationBuilder.DropColumn(
                name: "ShowPixPrice",
                table: "StoreSettings");
        }
    }
}
