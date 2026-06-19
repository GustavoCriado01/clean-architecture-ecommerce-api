using Amazon.S3;
using Microsoft.Extensions.Options;
using Store.Infrastructure.Options;

namespace Store.Infrastructure.Services.Storage;

/// <summary>
/// Provider de produção: Cloudflare R2 via API compatível com S3.
/// As credenciais vêm de variáveis de ambiente (nunca do código).
/// </summary>
internal sealed class CloudflareR2StorageProvider : S3CompatibleFileStorageProvider
{
    private readonly R2Options _r2;

    public CloudflareR2StorageProvider(IAmazonS3 client, IOptions<StorageOptions> options)
    {
        Client = client;
        _r2 = options.Value.R2;
    }

    protected override IAmazonS3 Client { get; }

    protected override string BucketName =>
        _r2.BucketName ?? throw new InvalidOperationException("Storage:R2:BucketName não configurado.");

    public override string GetPublicUrl(string storageKey)
    {
        var baseUrl = _r2.PublicBaseUrl?.TrimEnd('/')
            ?? throw new InvalidOperationException("Storage:R2:PublicBaseUrl não configurado.");
        return $"{baseUrl}/{storageKey}";
    }
}
