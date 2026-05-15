using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Services;
using Store.Infrastructure.Options;

namespace Store.Infrastructure.Services.Storage;

internal sealed class LocalFileStorageService : IFileStorageService
{
    private readonly StorageOptions _options;

    public LocalFileStorageService(IOptions<StorageOptions> options)
    {
        _options = options.Value;
    }

    public async Task<Uri> UploadAsync(
        Stream content,
        string fileName,
        string contentType,
        CancellationToken cancellationToken)
    {
        var basePath = ResolveBasePath();
        Directory.CreateDirectory(basePath);

        var extension = Path.GetExtension(fileName);
        var storedName = $"{Guid.NewGuid():N}{extension}";
        var fullPath = Path.Combine(basePath, storedName);

        await using var output = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await content.CopyToAsync(output, cancellationToken);

        if (!string.IsNullOrWhiteSpace(_options.PublicBaseUrl))
            return new Uri(new Uri(_options.PublicBaseUrl.TrimEnd('/') + "/"), storedName);

        return new Uri(fullPath);
    }

    public Task DeleteAsync(Uri location, CancellationToken cancellationToken)
    {
        var basePath = ResolveBasePath();

        string targetPath;
        if (location.IsFile)
        {
            targetPath = location.LocalPath;
        }
        else
        {
            var fileName = Path.GetFileName(location.AbsolutePath);
            targetPath = Path.Combine(basePath, fileName);
        }

        var resolved = Path.GetFullPath(targetPath);
        var resolvedBase = Path.GetFullPath(basePath);

        if (!resolved.StartsWith(resolvedBase, StringComparison.Ordinal))
            return Task.CompletedTask;

        if (File.Exists(resolved))
            File.Delete(resolved);

        return Task.CompletedTask;
    }

    private string ResolveBasePath() => Path.GetFullPath(_options.LocalBasePath);
}
