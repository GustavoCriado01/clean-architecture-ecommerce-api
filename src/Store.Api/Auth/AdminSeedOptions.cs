namespace Store.Api.Auth;

public sealed class AdminSeedOptions
{
    public const string SectionName = "Auth:AdminSeed";

    public string Name { get; set; } = "Administrador";
    public string? Email { get; set; }
    public string? Password { get; set; }
    public bool Enabled { get; set; }
}
