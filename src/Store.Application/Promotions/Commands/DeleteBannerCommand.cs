using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Auditing;
using Store.Domain.Promotions;

namespace Store.Application.Promotions.Commands;

public sealed record DeleteBannerCommand(Guid Id) : ICommand;

internal sealed class DeleteBannerCommandHandler : ICommandHandler<DeleteBannerCommand>
{
    private readonly IPromotionRepository _promotions;
    private readonly IFileStorageProvider _storage;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteBannerCommandHandler(
        IPromotionRepository promotions,
        IFileStorageProvider storage,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork)
    {
        _promotions = promotions;
        _storage = storage;
        _audit = audit;
        _unitOfWork = unitOfWork;
    }

    public async Task HandleAsync(DeleteBannerCommand command, CancellationToken cancellationToken)
    {
        var banner = await _promotions.GetBannerAsync(command.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(StorefrontBanner), command.Id);

        // Remove a imagem do storage (best-effort; não bloqueia a exclusão).
        if (!string.IsNullOrWhiteSpace(banner.ImageStorageKey))
            await _storage.DeleteAsync(banner.ImageStorageKey, cancellationToken);

        _promotions.RemoveBanner(banner);

        await _audit.LogAsync(
            AdminAuditAction.PromotionDeleted,
            AuditedEntityType.Promotion,
            banner.Id.ToString(),
            banner.Title,
            $"Banner \"{banner.Title}\" ({banner.Placement}) excluído.",
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
