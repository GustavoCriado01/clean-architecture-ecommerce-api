namespace Store.Application.Abstractions.Services;

/// <summary>
/// Otimização de imagem desacoplada da biblioteca concreta (ImageSharp hoje).
/// Recebe o upload original e devolve a versão otimizada + thumbnail em WebP.
/// </summary>
public interface IImageProcessor
{
    Task<ProcessedImage> ProcessAsync(Stream source, CancellationToken cancellationToken);
}

/// <summary>
/// Resultado da otimização. Os streams são posicionados em 0 e ficam sob
/// responsabilidade do chamador (devem ser descartados após o upload).
/// </summary>
public sealed class ProcessedImage : IDisposable
{
    public required Stream Original { get; init; }
    public required Stream Thumbnail { get; init; }
    public string ContentType => "image/webp";
    public string Extension => ".webp";

    public void Dispose()
    {
        Original.Dispose();
        Thumbnail.Dispose();
    }
}
