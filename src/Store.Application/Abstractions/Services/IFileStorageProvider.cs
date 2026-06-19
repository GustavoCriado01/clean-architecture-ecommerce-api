namespace Store.Application.Abstractions.Services;

/// <summary>
/// Abstração de object storage. O resto da aplicação depende apenas deste
/// contrato — nunca de Cloudflare R2, AWS S3 ou Azure Blob diretamente.
/// As implementações vivem em Store.Infrastructure.
/// </summary>
public interface IFileStorageProvider
{
    /// <summary>Envia o conteúdo para a key informada e devolve metadados.</summary>
    Task<FileStorageResult> UploadAsync(FileStorageUpload upload, CancellationToken cancellationToken);

    /// <summary>Remove o objeto pela storage key (idempotente / best-effort).</summary>
    Task DeleteAsync(string storageKey, CancellationToken cancellationToken);

    /// <summary>Resolve a URL pública a partir da storage key.</summary>
    string GetPublicUrl(string storageKey);
}

/// <summary>Dados de entrada de um upload (a key é definida pela Application).</summary>
public sealed record FileStorageUpload(Stream Content, string StorageKey, string ContentType);

/// <summary>Resultado de um upload, com tudo que a Application precisa persistir.</summary>
public sealed record FileStorageResult(string StorageKey, string PublicUrl, string ContentType, long SizeBytes);
