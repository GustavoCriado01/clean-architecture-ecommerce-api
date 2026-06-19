using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Services;
using Store.Infrastructure.Options;

namespace Store.Infrastructure.Services.Storage;

/// <summary>
/// Provider de desenvolvimento: grava os objetos no sistema de arquivos local,
/// preservando o layout de pastas das storage keys.
/// </summary>
internal sealed class LocalFileStorageProvider : IFileStorageProvider
{
    private readonly StorageOptions _options;

    public LocalFileStorageProvider(IOptions<StorageOptions> options)
    {
        _options = options.Value;
    }

    public async Task<FileStorageResult> UploadAsync(FileStorageUpload upload, CancellationToken cancellationToken)
    {
        var fullPath = ResolveKeyPath(upload.StorageKey);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        await using (var output = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await upload.Content.CopyToAsync(output, cancellationToken);
        }

        var size = new FileInfo(fullPath).Length;
        return new FileStorageResult(upload.StorageKey, GetPublicUrl(upload.StorageKey), upload.ContentType, size);
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken)
    {
        var resolved = ResolveKeyPath(storageKey);
        var resolvedBase = Path.GetFullPath(_options.LocalBasePath);

        // Guard contra path traversal: só apaga dentro da base.
        if (!resolved.StartsWith(resolvedBase, StringComparison.Ordinal))
            return Task.CompletedTask;

        if (File.Exists(resolved))
            File.Delete(resolved);

        return Task.CompletedTask;
    }

    public string GetPublicUrl(string storageKey)
    {
        if (!string.IsNullOrWhiteSpace(_options.PublicBaseUrl))
            return $"{_options.PublicBaseUrl.TrimEnd('/')}/{storageKey}";

        return new Uri(ResolveKeyPath(storageKey)).ToString();
    }

    private string ResolveKeyPath(string storageKey)
    {
        var basePath = Path.GetFullPath(_options.LocalBasePath);
        // Normaliza separadores ('/' nas keys → separador do SO).
        var relative = storageKey.Replace('/', Path.DirectorySeparatorChar);
        return Path.GetFullPath(Path.Combine(basePath, relative));
    }
}
