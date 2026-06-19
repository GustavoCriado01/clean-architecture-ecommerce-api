using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Services;
using Store.Infrastructure.Options;

namespace Store.Infrastructure.Services.Storage;

/// <summary>
/// Provider alternativo: Azure Blob Storage. A storage key vira o nome do blob
/// dentro do container, preservando o layout de pastas.
/// </summary>
internal sealed class AzureBlobFileStorageProvider : IFileStorageProvider
{
    private readonly BlobServiceClient _client;
    private readonly StorageOptions _options;

    public AzureBlobFileStorageProvider(BlobServiceClient client, IOptions<StorageOptions> options)
    {
        _client = client;
        _options = options.Value;
    }

    public async Task<FileStorageResult> UploadAsync(FileStorageUpload upload, CancellationToken cancellationToken)
    {
        var container = _client.GetBlobContainerClient(_options.AzureContainer);
        await container.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: cancellationToken);

        var blob = container.GetBlobClient(upload.StorageKey);
        if (upload.Content.CanSeek)
            upload.Content.Position = 0;

        await blob.UploadAsync(
            upload.Content,
            new BlobHttpHeaders { ContentType = upload.ContentType },
            cancellationToken: cancellationToken);

        var size = upload.Content.CanSeek ? upload.Content.Length : 0;
        return new FileStorageResult(upload.StorageKey, GetPublicUrl(upload.StorageKey), upload.ContentType, size);
    }

    public async Task DeleteAsync(string storageKey, CancellationToken cancellationToken)
    {
        var container = _client.GetBlobContainerClient(_options.AzureContainer);
        var blob = container.GetBlobClient(storageKey);
        await blob.DeleteIfExistsAsync(cancellationToken: cancellationToken);
    }

    public string GetPublicUrl(string storageKey)
    {
        if (!string.IsNullOrWhiteSpace(_options.PublicBaseUrl))
            return $"{_options.PublicBaseUrl.TrimEnd('/')}/{storageKey}";

        var container = _client.GetBlobContainerClient(_options.AzureContainer);
        return container.GetBlobClient(storageKey).Uri.ToString();
    }
}
