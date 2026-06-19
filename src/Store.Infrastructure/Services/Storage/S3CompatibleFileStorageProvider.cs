using Amazon.S3;
using Amazon.S3.Model;
using Store.Application.Abstractions.Services;

namespace Store.Infrastructure.Services.Storage;

/// <summary>
/// Base para qualquer storage compatível com a API S3 (Cloudflare R2, AWS S3,
/// MinIO, etc.). Concentra o Put/Delete; as subclasses só fornecem o cliente,
/// o bucket e como resolver a URL pública.
/// </summary>
internal abstract class S3CompatibleFileStorageProvider : IFileStorageProvider
{
    protected abstract IAmazonS3 Client { get; }
    protected abstract string BucketName { get; }

    public abstract string GetPublicUrl(string storageKey);

    public async Task<FileStorageResult> UploadAsync(FileStorageUpload upload, CancellationToken cancellationToken)
    {
        // Materializa o tamanho de forma confiável (streams de webp processado
        // são seekable; ainda assim normalizamos a posição em 0).
        if (upload.Content.CanSeek)
            upload.Content.Position = 0;

        var request = new PutObjectRequest
        {
            BucketName = BucketName,
            Key = upload.StorageKey,
            InputStream = upload.Content,
            ContentType = upload.ContentType,
            AutoCloseStream = false,
            DisablePayloadSigning = true, // R2 não suporta chunked signing.
        };

        await Client.PutObjectAsync(request, cancellationToken);

        var size = upload.Content.CanSeek ? upload.Content.Length : 0;
        return new FileStorageResult(upload.StorageKey, GetPublicUrl(upload.StorageKey), upload.ContentType, size);
    }

    public async Task DeleteAsync(string storageKey, CancellationToken cancellationToken)
    {
        await Client.DeleteObjectAsync(
            new DeleteObjectRequest { BucketName = BucketName, Key = storageKey },
            cancellationToken);
    }
}
