using Npgsql;

namespace Store.IntegrationTests.Persistence;

[Collection(IntegrationCollection.Name)]
public sealed class MigrationsSmokeTests
{
    private static readonly string[] ExpectedTables =
    {
        "Products",
        "Categories",
        "Customers",
        "CustomerAddresses",
        "Carts",
        "CartItems",
        "Orders",
        "OrderItems",
        "Payments",
        "Coupons",
        "__EFMigrationsHistory",
    };

    private readonly PostgresFixture _postgres;

    public MigrationsSmokeTests(PostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Migration_Applied_ExpectedTablesExist()
    {
        var found = await ListPublicTablesAsync();

        foreach (var expected in ExpectedTables)
            found.Should().Contain(expected, $"a tabela '{expected}' deveria existir após MigrateAsync");
    }

    [Fact]
    public async Task Migration_RecordedInHistory()
    {
        await using var conn = new NpgsqlConnection(_postgres.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(
            "select count(*) from \"__EFMigrationsHistory\"", conn);
        var count = Convert.ToInt32(await cmd.ExecuteScalarAsync());

        count.Should().BeGreaterThan(0, "pelo menos uma migration deve estar registrada");
    }

    private async Task<HashSet<string>> ListPublicTablesAsync()
    {
        var tables = new HashSet<string>(StringComparer.Ordinal);
        await using var conn = new NpgsqlConnection(_postgres.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(
            "select tablename from pg_catalog.pg_tables where schemaname = 'public'", conn);
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            tables.Add(reader.GetString(0));
        return tables;
    }
}
