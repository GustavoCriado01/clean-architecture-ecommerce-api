namespace Store.Application.Abstractions.Services;

public interface IFileStorageService
{
    Task<Uri> UploadAsync(
        Stream content,
        string fileName,
        string contentType,
        CancellationToken cancellationToken);

    Task DeleteAsync(Uri location, CancellationToken cancellationToken);
}
