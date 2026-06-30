using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Products;
using Store.Domain.Reviews;

namespace Store.Application.Reviews.Commands;

/// <summary>
/// Cria (ou atualiza, se já existir) a avaliação do cliente para um produto.
/// Exige cliente logado — o <c>CustomerId</c> vem do contexto de autenticação.
/// </summary>
public sealed record CreateReviewCommand(
    Guid ProductId,
    Guid CustomerId,
    int Rating,
    string Comment) : ICommand<ReviewDto>;

internal sealed class CreateReviewCommandValidator : AbstractValidator<CreateReviewCommand>
{
    public CreateReviewCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.Rating).InclusiveBetween(1, 5);
        RuleFor(x => x.Comment).NotEmpty().MaximumLength(1000);
    }
}

internal sealed class CreateReviewCommandHandler : ICommandHandler<CreateReviewCommand, ReviewDto>
{
    private readonly IReviewRepository _reviews;
    private readonly IProductRepository _products;
    private readonly ICustomerRepository _customers;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<CreateReviewCommand> _validator;

    public CreateReviewCommandHandler(
        IReviewRepository reviews,
        IProductRepository products,
        ICustomerRepository customers,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IValidator<CreateReviewCommand> validator)
    {
        _reviews = reviews;
        _products = products;
        _customers = customers;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _validator = validator;
    }

    public async Task<ReviewDto> HandleAsync(CreateReviewCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var product = await _products.GetByIdAsync(command.ProductId, cancellationToken);
        if (product is null || !product.IsActive || product.IsDeleted)
            throw new NotFoundException(nameof(Product), command.ProductId);

        var now = _clock.UtcNow;
        var existing = await _reviews.GetByProductAndCustomerAsync(command.ProductId, command.CustomerId, cancellationToken);

        ProductReview review;
        if (existing is not null)
        {
            existing.EditByCustomer(command.Rating, command.Comment, now);
            review = existing;
        }
        else
        {
            var customer = await _customers.GetByIdAsync(command.CustomerId, cancellationToken);
            var name = customer?.Name ?? "Cliente";
            review = new ProductReview(command.ProductId, command.CustomerId, name, command.Rating, command.Comment, now);
            _reviews.Add(review);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var loved = await _reviews.CountReactionsAsync(new[] { review.Id }, cancellationToken);
        return ReviewMapping.ToDto(review, loved.GetValueOrDefault(review.Id), lovedByMe: false, mine: true);
    }
}
