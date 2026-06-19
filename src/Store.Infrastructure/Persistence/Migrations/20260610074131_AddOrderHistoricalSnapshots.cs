using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Store.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderHistoricalSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CardBrand",
                table: "Payments",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CardLast4",
                table: "Payments",
                type: "character varying(4)",
                maxLength: 4,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Installments",
                table: "Payments",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Provider",
                table: "Payments",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CouponSnapshot_Code",
                table: "Orders",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CouponSnapshot_Description",
                table: "Orders",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CouponSnapshot_DiscountAmount",
                table: "Orders",
                type: "numeric(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CouponSnapshot_DiscountCurrency",
                table: "Orders",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CouponSnapshot_Type",
                table: "Orders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CouponSnapshot_Value",
                table: "Orders",
                type: "numeric(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CustomerSnapshot_Document",
                table: "Orders",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CustomerSnapshot_Email",
                table: "Orders",
                type: "character varying(254)",
                maxLength: 254,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "CustomerSnapshot_Name",
                table: "Orders",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "CustomerSnapshot_Phone",
                table: "Orders",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CustomerSnapshot_Type",
                table: "Orders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ShippingAddress_RecipientDocument",
                table: "Orders",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ShippingAddress_RecipientName",
                table: "Orders",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ShippingAddress_RecipientPhone",
                table: "Orders",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ShippingSnapshot_Cost",
                table: "Orders",
                type: "numeric(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "ShippingSnapshot_Currency",
                table: "Orders",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ShippingSnapshot_DestinationZipCode",
                table: "Orders",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ShippingSnapshot_EstimatedDeliveryDays",
                table: "Orders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ShippingSnapshot_ServiceName",
                table: "Orders",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LineTotal_Amount",
                table: "OrderItems",
                type: "numeric(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "LineTotal_Currency",
                table: "OrderItems",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "OriginalUnitPrice_Amount",
                table: "OrderItems",
                type: "numeric(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "OriginalUnitPrice_Currency",
                table: "OrderItems",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "PriceSource",
                table: "OrderItems",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "ProductCategoryId",
                table: "OrderItems",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "ProductCategoryName",
                table: "OrderItems",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProductImageUrl",
                table: "OrderItems",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProductSku",
                table: "OrderItems",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Document",
                table: "Customers",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Type",
                table: "Customers",
                type: "integer",
                nullable: true);

            // ===================================================================
            // BACKFILL (ADR-037) — popula os snapshots dos pedidos existentes a
            // partir do que é derivável (preços já no item) e do estado ATUAL de
            // produto/cliente/cupom (não há histórico anterior). Fallbacks claros
            // para produto/cliente removidos. Limitações em docs/database.md.
            // ===================================================================
            migrationBuilder.Sql(@"
-- OrderItems: preços derivados (o preço aplicado já estava em UnitPrice).
UPDATE ""OrderItems"" SET
    ""OriginalUnitPrice_Amount"" = ""UnitPrice_Amount"",
    ""OriginalUnitPrice_Currency"" = ""UnitPrice_Currency"",
    ""LineTotal_Amount"" = ""UnitPrice_Amount"" * ""Quantity"",
    ""LineTotal_Currency"" = ""UnitPrice_Currency"",
    ""PriceSource"" = 1,
    ""ProductSku"" = '—';

-- OrderItems: snapshot do produto a partir do estado atual (quando ainda existe).
UPDATE ""OrderItems"" oi SET
    ""ProductSku"" = p.""Sku"",
    ""ProductCategoryId"" = p.""CategoryId"",
    ""ProductCategoryName"" = c.""Name""
FROM ""Products"" p
LEFT JOIN ""Categories"" c ON c.""Id"" = p.""CategoryId""
WHERE oi.""ProductId"" = p.""Id"";

UPDATE ""OrderItems"" oi SET ""ProductImageUrl"" = pi.""Url""
FROM ""ProductImages"" pi
WHERE pi.""ProductId"" = oi.""ProductId"" AND pi.""IsMain"" = TRUE;

-- Orders: snapshot de cliente + destinatário (estado atual do cadastro).
UPDATE ""Orders"" o SET
    ""CustomerSnapshot_Name"" = cu.""Name"",
    ""CustomerSnapshot_Email"" = cu.""Email"",
    ""CustomerSnapshot_Phone"" = cu.""Phone"",
    ""CustomerSnapshot_Document"" = cu.""Document"",
    ""CustomerSnapshot_Type"" = cu.""Type"",
    ""ShippingAddress_RecipientName"" = cu.""Name"",
    ""ShippingAddress_RecipientPhone"" = cu.""Phone""
FROM ""Customers"" cu
WHERE o.""CustomerId"" = cu.""Id"";

-- Fallbacks p/ cliente removido (mantém NOT NULL coerente).
UPDATE ""Orders"" SET ""CustomerSnapshot_Name"" = 'Cliente'
WHERE ""CustomerSnapshot_Name"" IS NULL OR ""CustomerSnapshot_Name"" = '';
UPDATE ""Orders"" SET ""CustomerSnapshot_Email"" = 'desconhecido@local'
WHERE ""CustomerSnapshot_Email"" IS NULL OR ""CustomerSnapshot_Email"" = '';
UPDATE ""Orders"" SET ""ShippingAddress_RecipientName"" = ""CustomerSnapshot_Name""
WHERE ""ShippingAddress_RecipientName"" IS NULL OR ""ShippingAddress_RecipientName"" = '';

-- Orders: snapshot de frete = custo já salvo + CEP de destino do endereço.
UPDATE ""Orders"" SET
    ""ShippingSnapshot_Cost"" = ""ShippingCost_Amount"",
    ""ShippingSnapshot_Currency"" = ""ShippingCost_Currency"",
    ""ShippingSnapshot_DestinationZipCode"" = ""ShippingAddress_ZipCode"";

-- Orders: snapshot de cupom quando houve cupom (regra atual quando o cupom existe;
-- senão, deriva do desconto já aplicado).
UPDATE ""Orders"" o SET
    ""CouponSnapshot_Code"" = o2.""CouponCode"",
    ""CouponSnapshot_DiscountAmount"" = o2.""Discount_Amount"",
    ""CouponSnapshot_DiscountCurrency"" = o2.""Discount_Currency"",
    ""CouponSnapshot_Type"" = COALESCE(co.""Type"", 2),
    ""CouponSnapshot_Value"" = COALESCE(co.""Value"", o2.""Discount_Amount""),
    ""CouponSnapshot_Description"" = co.""Description""
FROM ""Orders"" o2
LEFT JOIN ""Coupons"" co ON co.""Code"" = o2.""CouponCode""
WHERE o.""Id"" = o2.""Id"" AND o2.""CouponCode"" IS NOT NULL;
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CardBrand",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "CardLast4",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "Installments",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "Provider",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "CouponSnapshot_Code",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CouponSnapshot_Description",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CouponSnapshot_DiscountAmount",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CouponSnapshot_DiscountCurrency",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CouponSnapshot_Type",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CouponSnapshot_Value",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CustomerSnapshot_Document",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CustomerSnapshot_Email",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CustomerSnapshot_Name",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CustomerSnapshot_Phone",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CustomerSnapshot_Type",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ShippingAddress_RecipientDocument",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ShippingAddress_RecipientName",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ShippingAddress_RecipientPhone",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ShippingSnapshot_Cost",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ShippingSnapshot_Currency",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ShippingSnapshot_DestinationZipCode",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ShippingSnapshot_EstimatedDeliveryDays",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ShippingSnapshot_ServiceName",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "LineTotal_Amount",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "LineTotal_Currency",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "OriginalUnitPrice_Amount",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "OriginalUnitPrice_Currency",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "PriceSource",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "ProductCategoryId",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "ProductCategoryName",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "ProductImageUrl",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "ProductSku",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "Document",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "Type",
                table: "Customers");
        }
    }
}
