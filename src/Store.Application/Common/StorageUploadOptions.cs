namespace Store.Application.Common;

/// <summary>
/// Subconjunto das opções de storage que a Application precisa conhecer para
/// validar uploads. Vinculada à mesma seção "Storage" do appsettings (a
/// Infrastructure tem a versão completa com credenciais).
/// </summary>
public sealed class StorageUploadOptions
{
    public const string SectionName = "Storage";

    public int MaxUploadSizeMb { get; set; } = 15;

    public long MaxUploadSizeBytes => MaxUploadSizeMb * 1024L * 1024L;
}
