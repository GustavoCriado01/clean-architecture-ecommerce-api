using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Services;
using Store.Infrastructure.Options;

namespace Store.Infrastructure.Services.Storage;

internal sealed class AzureBlobFileStorageService : IFileStorageService
{
    private readonly BlobServiceClient _client;
    private readonly StorageOptions _options;

    public AzureBlobFileStorageService(BlobServiceClient client, IOptions<StorageOptions> options)
    {
        _client = client;
        _options = options.Value;
    }

    public async Task<Uri> UploadAsync(
        Stream content,
        string fileName,
        string contentType,
        CancellationToken cancellationToken)
    {
        var container = _client.GetBlobContainerClient(_options.AzureContainer);
        await container.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: cancellationToken);

        var extension = Path.GetExtension(fileName);
        var blobName = $"{Guid.NewGuid():N}{extension}";
        var blob = container.GetBlobClient(blobName);

        await blob.UploadAsync(
            content,
            new BlobHttpHeaders { ContentType = contentType },
            cancellationToken: cancellationToken);

        return blob.Uri;
    }

    public async Task DeleteAsync(Uri location, CancellationToken cancellationToken)
    {
        var container = _client.GetBlobContainerClient(_options.AzureContainer);
        var blobName = Path.GetFileName(location.AbsolutePath);
        var blob = container.GetBlobClient(blobName);
        await blob.DeleteIfExistsAsync(cancellationToken: cancellationToken);
    }
}
