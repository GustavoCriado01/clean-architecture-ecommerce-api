using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Reviews;

namespace Store.Application.Reviews.Commands;

/// <summary>Alterna a reação "amei" do cliente logado em uma avaliação.</summary>
public sealed record ToggleReviewLoveCommand(Guid ReviewId, Guid CustomerId) : ICommand<ToggleLoveResultDto>;

internal sealed class ToggleReviewLoveCommandHandler : ICommandHandler<ToggleReviewLoveCommand, ToggleLoveResultDto>
{
    private readonly IReviewRepository _reviews;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public ToggleReviewLoveCommandHandler(IReviewRepository reviews, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    {
        _reviews = reviews;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ToggleLoveResultDto> HandleAsync(ToggleReviewLoveCommand command, CancellationToken cancellationToken)
    {
        var review = await _reviews.GetByIdAsync(command.ReviewId, cancellationToken)
            ?? throw new NotFoundException(nameof(ProductReview), command.ReviewId);

        var existing = await _reviews.GetReactionAsync(review.Id, command.CustomerId, cancellationToken);
        bool loved;
        if (existing is not null)
        {
            _reviews.RemoveReaction(existing);
            loved = false;
        }
        else
        {
            _reviews.AddReaction(new ProductReviewReaction(review.Id, command.CustomerId, _clock.UtcNow));
            loved = true;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var counts = await _reviews.CountReactionsAsync(new[] { review.Id }, cancellationToken);
        return new ToggleLoveResultDto(loved, counts.GetValueOrDefault(review.Id));
    }
}
