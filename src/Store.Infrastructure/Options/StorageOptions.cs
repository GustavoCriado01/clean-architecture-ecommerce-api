namespace Store.Infrastructure.Options;

public enum StorageProvider
{
    Local,
    CloudflareR2,
    AzureBlob,
}

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    public StorageProvider Provider { get; set; } = StorageProvider.Local;

    /// <summary>Tamanho máximo de upload aceito (MB). Validado na Application/API.</summary>
    public int MaxUploadSizeMb { get; set; } = 15;

    // ---- Local ------------------------------------------------------------
    public string LocalBasePath { get; set; } = "./storage";

    /// <summary>Base pública para servir os arquivos locais (ex.: /uploads).</summary>
    public string? PublicBaseUrl { get; set; }

    // ---- Cloudflare R2 (compatível S3) ------------------------------------
    public R2Options R2 { get; set; } = new();

    // ---- Azure Blob -------------------------------------------------------
    public string? AzureConnectionString { get; set; }
    public string AzureContainer { get; set; } = "uploads";

    public long MaxUploadSizeBytes => MaxUploadSizeMb * 1024L * 1024L;
}

public sealed class R2Options
{
    public string? AccountId { get; set; }
    public string? AccessKeyId { get; set; }
    public string? SecretAccessKey { get; set; }
    public string? BucketName { get; set; }

    /// <summary>
    /// Base pública das imagens (domínio custom do R2 ou r2.dev). Ex.:
    /// https://cdn.minhaloja.com ou https://pub-xxxx.r2.dev
    /// </summary>
    public string? PublicBaseUrl { get; set; }

    /// <summary>Endpoint S3 do R2: https://{accountId}.r2.cloudflarestorage.com</summary>
    public string ServiceUrl => $"https://{AccountId}.r2.cloudflarestorage.com";
}
