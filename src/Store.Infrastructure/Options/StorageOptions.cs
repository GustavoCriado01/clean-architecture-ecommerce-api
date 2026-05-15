namespace Store.Infrastructure.Options;

public enum StorageProvider
{
    Local,
    AzureBlob,
}

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    public StorageProvider Provider { get; set; } = StorageProvider.Local;
    public string LocalBasePath { get; set; } = "./storage";
    public string? PublicBaseUrl { get; set; }
    public string? AzureConnectionString { get; set; }
    public string AzureContainer { get; set; } = "uploads";
}
