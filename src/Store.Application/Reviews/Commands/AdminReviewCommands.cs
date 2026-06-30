using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Auditing;
using Store.Domain.Reviews;

namespace Store.Application.Reviews.Commands;

// ---- Responder ----
public sealed record ReplyToReviewCommand(Guid ReviewId, string? Reply) : ICommand<ReviewDto>;

internal sealed class ReplyToReviewCommandHandler : ICommandHandler<ReplyToReviewCommand, ReviewDto>
{
    private readonly IReviewRepository _reviews;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public ReplyToReviewCommandHandler(IReviewRepository reviews, IAdminAuditLogger audit, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    {
        _reviews = reviews;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ReviewDto> HandleAsync(ReplyToReviewCommand command, CancellationToken cancellationToken)
    {
        var review = await _reviews.GetByIdAsync(command.ReviewId, cancellationToken)
            ?? throw new NotFoundException(nameof(ProductReview), command.ReviewId);

        review.SetAdminReply(command.Reply, _clock.UtcNow);

        await _audit.LogAsync(AdminAuditAction.ReviewReplied, AuditedEntityType.ProductReview,
            review.Id.ToString(), review.CustomerName, "Resposta da loja a uma avaliação.",
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        var counts = await _reviews.CountReactionsAsync(new[] { review.Id }, cancellationToken);
        return ReviewMapping.ToDto(review, counts.GetValueOrDefault(review.Id), lovedByMe: false, mine: false);
    }
}

// ---- Moderar (amei / resolvido) ----
public sealed record ModerateReviewCommand(Guid ReviewId, bool? AdminLoved, bool? AdminResolved) : ICommand<ReviewDto>;

internal sealed class ModerateReviewCommandHandler : ICommandHandler<ModerateReviewCommand, ReviewDto>
{
    private readonly IReviewRepository _reviews;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public ModerateReviewCommandHandler(IReviewRepository reviews, IAdminAuditLogger audit, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    {
        _reviews = reviews;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ReviewDto> HandleAsync(ModerateReviewCommand command, CancellationToken cancellationToken)
    {
        var review = await _reviews.GetByIdAsync(command.ReviewId, cancellationToken)
            ?? throw new NotFoundException(nameof(ProductReview), command.ReviewId);

        var now = _clock.UtcNow;
        if (command.AdminLoved is { } loved) review.SetAdminLoved(loved, now);
        if (command.AdminResolved is { } resolved) review.SetAdminResolved(resolved, now);

        await _audit.LogAsync(AdminAuditAction.ReviewModerated, AuditedEntityType.ProductReview,
            review.Id.ToString(), review.CustomerName, "Reação da loja a uma avaliação (amei/resolvido).",
            after: new { command.AdminLoved, command.AdminResolved }, cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        var counts = await _reviews.CountReactionsAsync(new[] { review.Id }, cancellationToken);
        return ReviewMapping.ToDto(review, counts.GetValueOrDefault(review.Id), lovedByMe: false, mine: false);
    }
}

// ---- Excluir ----
public sealed record DeleteReviewCommand(Guid ReviewId) : ICommand;

internal sealed class DeleteReviewCommandHandler : ICommandHandler<DeleteReviewCommand>
{
    private readonly IReviewRepository _reviews;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteReviewCommandHandler(IReviewRepository reviews, IAdminAuditLogger audit, IUnitOfWork unitOfWork)
    {
        _reviews = reviews;
        _audit = audit;
        _unitOfWork = unitOfWork;
    }

    public async Task HandleAsync(DeleteReviewCommand command, CancellationToken cancellationToken)
    {
        var review = await _reviews.GetByIdAsync(command.ReviewId, cancellationToken)
            ?? throw new NotFoundException(nameof(ProductReview), command.ReviewId);

        _reviews.Remove(review);

        await _audit.LogAsync(AdminAuditAction.ReviewDeleted, AuditedEntityType.ProductReview,
            review.Id.ToString(), review.CustomerName, "Avaliação excluída pela moderação.",
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
