using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;
using Store.Application.Abstractions.Services;

namespace Store.Infrastructure.Services.Imaging;

/// <summary>
/// Otimização de imagem com SixLabors.ImageSharp: reencoda o original em WebP
/// (limitando a dimensão máxima) e gera um thumbnail WebP. Mantém boa qualidade
/// visual sem armazenar arquivos enormes.
/// </summary>
internal sealed class ImageSharpImageProcessor : IImageProcessor
{
    private const int MaxDimension = 1600;
    private const int ThumbnailDimension = 400;
    private const int Quality = 80;

    public async Task<ProcessedImage> ProcessAsync(Stream source, CancellationToken cancellationToken)
    {
        if (source.CanSeek)
            source.Position = 0;

        using var image = await Image.LoadAsync(source, cancellationToken);

        var original = await EncodeWebpAsync(image, MaxDimension, cancellationToken);
        var thumbnail = await EncodeWebpAsync(image, ThumbnailDimension, cancellationToken);

        return new ProcessedImage { Original = original, Thumbnail = thumbnail };
    }

    private static async Task<Stream> EncodeWebpAsync(Image source, int maxDimension, CancellationToken cancellationToken)
    {
        // Clona para não mutar a instância base entre original e thumb.
        using var clone = source.Clone(ctx =>
        {
            if (source.Width > maxDimension || source.Height > maxDimension)
            {
                ctx.Resize(new ResizeOptions
                {
                    Mode = ResizeMode.Max,
                    Size = new Size(maxDimension, maxDimension),
                });
            }
        });

        var output = new MemoryStream();
        await clone.SaveAsWebpAsync(output, new WebpEncoder { Quality = Quality }, cancellationToken);
        output.Position = 0;
        return output;
    }
}
