using Store.Application.Abstractions.Services;

namespace Store.Infrastructure.Services.Storage;

/// <summary>
/// Decorator de resiliência (ADR-039) sobre o provider de storage: aplica a
/// pipeline "storage" (timeout + retry com backoff em falhas transitórias) ao
/// upload e ao delete. O conteúdo é bufferizado para permitir reenvio seguro em
/// retry (stream relido do início). NÃO mascara falha como sucesso: se o upload
/// falhar definitivamente, a exceção propaga e a Application não persiste a URL.
/// </summary>
internal sealed class ResilientFileStorageProvider : IFileStorageProvider
{
    private readonly IFileStorageProvider _inner;
    private readonly IResilienceExecutor _resilience;

    public ResilientFileStorageProvider(IFileStorageProvider inner, IResilienceExecutor resilience)
    {
        _inner = inner;
        _resilience = resilience;
    }

    public async Task<FileStorageResult> UploadAsync(FileStorageUpload upload, CancellationToken cancellationToken)
    {
        // Buffer para reenvio em retry — o stream de origem pode não ser re-seekável.
        await using var buffer = new MemoryStream();
        await upload.Content.CopyToAsync(buffer, cancellationToken);

        return await _resilience.ExecuteAsync(
            ResiliencePipelines.Storage,
            "storage-upload",
            async token =>
            {
                buffer.Position = 0;
                var attempt = new FileStorageUpload(buffer, upload.StorageKey, upload.ContentType);
                return await _inner.UploadAsync(attempt, token);
            },
            cancellationToken);
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken) =>
        _resilience.ExecuteAsync(
            ResiliencePipelines.Storage,
            "storage-delete",
            token => _inner.DeleteAsync(storageKey, token),
            cancellationToken);

    public string GetPublicUrl(string storageKey) => _inner.GetPublicUrl(storageKey);
}
