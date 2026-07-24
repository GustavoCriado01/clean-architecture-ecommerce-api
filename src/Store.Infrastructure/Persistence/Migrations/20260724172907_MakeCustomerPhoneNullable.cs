using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Store.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MakeCustomerPhoneNullable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1) DROP NOT NULL — operação de metadados no PostgreSQL, instantânea e
            //    sem reescrita da tabela (não trava "Customers" de forma perceptível).
            migrationBuilder.AlterColumn<string>(
                name: "Phone",
                table: "Customers",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20);

            // 2) Remove o DEFAULT '' herdado da migration AddCustomerPhone (o modelo EF
            //    não rastreia esse default; ele existe no nível do banco). Sem isto,
            //    inserts sem telefone voltariam a gravar '' em vez de NULL. No-op seguro
            //    caso o default já não exista.
            migrationBuilder.Sql(@"ALTER TABLE ""Customers"" ALTER COLUMN ""Phone"" DROP DEFAULT;");

            // 3) Normalização de dados: unifica os dois representantes de "sem telefone"
            //    ('' dos clientes antigos e NULL) em NULL. Evita que WHERE ""Phone"" IS NULL
            //    perca linhas. UPDATE de varredura única — trivial no volume atual.
            migrationBuilder.Sql(@"UPDATE ""Customers"" SET ""Phone"" = NULL WHERE ""Phone"" = '';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Reversão sensível: recolocar NOT NULL exige que não haja NULL. Backfill
            // NULL -> '' ANTES de reaplicar a restrição, restaurando o estado anterior
            // (coluna NOT NULL com defaultValue "").
            migrationBuilder.Sql(@"UPDATE ""Customers"" SET ""Phone"" = '' WHERE ""Phone"" IS NULL;");

            migrationBuilder.AlterColumn<string>(
                name: "Phone",
                table: "Customers",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldNullable: true);
        }
    }
}
