using Microsoft.Extensions.Configuration;
using Npgsql;

// DEV-only DB reset. Preserves Admin Customer + Products + Categories +
// EmailTemplates + EF migrations history + hangfire schema. Wipes everything else.

var env = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Development";
if (!string.Equals(env, "Development", StringComparison.OrdinalIgnoreCase))
{
    Console.Error.WriteLine($"[Store.DbReset] Refusing to run with ASPNETCORE_ENVIRONMENT='{env}'. Only 'Development' is allowed.");
    return 2;
}

var keepAdmin = !args.Contains("--no-keep-admin", StringComparer.OrdinalIgnoreCase);
var yes = args.Contains("--yes", StringComparer.OrdinalIgnoreCase);

var config = new ConfigurationBuilder()
    .AddJsonFile(
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Store.Api", "appsettings.Development.json"),
        optional: true)
    .AddEnvironmentVariables()
    .Build();

var connectionString = config.GetConnectionString("DefaultConnection")
    ?? Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine("[Store.DbReset] Missing connection string. Set ConnectionStrings__DefaultConnection or run from the repo root.");
    return 3;
}

Console.WriteLine("[Store.DbReset] Target environment: Development.");
Console.WriteLine("[Store.DbReset] Will preserve: Products, Categories, EmailTemplates, __EFMigrationsHistory, hangfire schema.");
Console.WriteLine(keepAdmin
    ? "[Store.DbReset] Will preserve: Customers WHERE \"Role\" = 'Admin'."
    : "[Store.DbReset] Will WIPE ALL Customers (--no-keep-admin).");

if (!yes)
{
    Console.Write("[Store.DbReset] Type 'reset' to proceed: ");
    var answer = Console.ReadLine();
    if (!string.Equals(answer, "reset", StringComparison.Ordinal))
    {
        Console.Error.WriteLine("[Store.DbReset] Aborted.");
        return 1;
    }
}

await using var conn = new NpgsqlConnection(connectionString);
await conn.OpenAsync();

await using var tx = await conn.BeginTransactionAsync();

// Order matters: FKs flow children → parents.
var deletes = new List<string>
{
    @"DELETE FROM ""CartItems""",
    @"DELETE FROM ""Payments""",
    @"DELETE FROM ""OrderItems""",
    @"DELETE FROM ""OrderStatusHistory""",
    @"DELETE FROM ""Orders""",
    @"DELETE FROM ""Carts""",
    @"DELETE FROM ""SavedPaymentMethods""",
    @"DELETE FROM ""CustomerAddresses""",
    keepAdmin
        ? @"DELETE FROM ""Customers"" WHERE ""Role"" <> 'Admin'"
        : @"DELETE FROM ""Customers""",
    @"DELETE FROM ""Coupons""",
};

foreach (var sql in deletes)
{
    await using var cmd = new NpgsqlCommand(sql, conn, tx);
    var affected = await cmd.ExecuteNonQueryAsync();
    Console.WriteLine($"[Store.DbReset]  -> {sql,-72}  ({affected} rows)");
}

await tx.CommitAsync();

Console.WriteLine("[Store.DbReset] Done.");
return 0;
