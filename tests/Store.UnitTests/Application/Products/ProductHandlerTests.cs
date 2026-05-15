using FluentValidation;
using Store.Application.Common;
using Store.Application.Products.Commands;
using Store.Application.Products.Queries;
using Store.Domain.Categories;
using Store.Domain.Products;
using Store.Domain.ValueObjects;
using Store.UnitTests.Domain;

namespace Store.UnitTests.Application.Products;

public sealed class ProductHandlerTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task CreateProduct_DuplicateSku_ThrowsValidationException()
    {
        _host.Products.ExistsBySkuAsync("SKU-1", Arg.Any<CancellationToken>()).Returns(true);

        var handler = _host.CommandHandler<CreateProductCommand, Guid>();
        var cmd = new CreateProductCommand("Mouse", "desc", "SKU-1", 10m, "BRL", 5, Guid.NewGuid());

        await FluentActions.Awaiting(() => handler.HandleAsync(cmd, default))
            .Should().ThrowAsync<ValidationException>().WithMessage("*SKU-1*");

        await _host.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        _host.Products.DidNotReceive().Add(Arg.Any<Product>());
    }

    [Fact]
    public async Task CreateProduct_CategoryNotFound_ThrowsNotFound()
    {
        var categoryId = Guid.NewGuid();
        _host.Categories.GetByIdAsync(categoryId, Arg.Any<CancellationToken>()).Returns((Category?)null);

        var handler = _host.CommandHandler<CreateProductCommand, Guid>();
        var cmd = new CreateProductCommand("Mouse", "desc", "SKU-1", 10m, "BRL", 5, categoryId);

        await FluentActions.Awaiting(() => handler.HandleAsync(cmd, default))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task CreateProduct_HappyPath_PersistsAndReturnsId()
    {
        var categoryId = Guid.NewGuid();
        var category = TestFactories.SampleCategory();
        _host.Products.ExistsBySkuAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);
        _host.Categories.GetByIdAsync(categoryId, Arg.Any<CancellationToken>()).Returns(category);

        var handler = _host.CommandHandler<CreateProductCommand, Guid>();
        var cmd = new CreateProductCommand("Mouse Gamer", "desc", "MOUSE-001", 50m, "BRL", 8, categoryId);

        var id = await handler.HandleAsync(cmd, default);

        id.Should().NotBeEmpty();
        _host.Products.Received(1).Add(Arg.Is<Product>(p =>
            p.Sku.Value == "MOUSE-001" &&
            p.CategoryId == categoryId &&
            p.Stock == 8));
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateProduct_InvalidInput_ThrowsValidationException()
    {
        var handler = _host.CommandHandler<CreateProductCommand, Guid>();
        var cmd = new CreateProductCommand("", "desc", "SK", -1m, "BR", -5, Guid.Empty);

        await FluentActions.Awaiting(() => handler.HandleAsync(cmd, default))
            .Should().ThrowAsync<ValidationException>();

        _host.Products.DidNotReceive().Add(Arg.Any<Product>());
        await _host.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateProduct_ProductNotFound_ThrowsNotFound()
    {
        var productId = Guid.NewGuid();
        _host.Products.GetByIdAsync(productId, Arg.Any<CancellationToken>()).Returns((Product?)null);

        var handler = _host.CommandHandler<UpdateProductCommand>();
        var cmd = new UpdateProductCommand(productId, "Mouse", "desc", 20m, "BRL", null, Guid.NewGuid());

        await FluentActions.Awaiting(() => handler.HandleAsync(cmd, default))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task UpdateProduct_CategoryChange_ChecksNewCategoryAndUpdates()
    {
        var oldCategoryId = Guid.NewGuid();
        var newCategoryId = Guid.NewGuid();
        var product = TestFactories.SampleProduct(categoryId: oldCategoryId);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);
        _host.Categories.GetByIdAsync(newCategoryId, Arg.Any<CancellationToken>())
            .Returns(TestFactories.SampleCategory("Periféricos", "perifericos"));

        var handler = _host.CommandHandler<UpdateProductCommand>();
        var cmd = new UpdateProductCommand(product.Id, "Mouse Pro", "novo desc", 60m, "BRL", null, newCategoryId);

        await handler.HandleAsync(cmd, default);

        product.Name.Should().Be("Mouse Pro");
        product.CategoryId.Should().Be(newCategoryId);
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateStock_Increase_CallsRepoAndSaves()
    {
        var product = TestFactories.SampleProduct(stock: 5);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var handler = _host.CommandHandler<UpdateStockCommand>();
        await handler.HandleAsync(new UpdateStockCommand(product.Id, 3, StockAdjustment.Increase), default);

        product.Stock.Should().Be(8);
        _host.Products.Received(1).Update(product);
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateStock_Decrease_RemovesFromStock()
    {
        var product = TestFactories.SampleProduct(stock: 10);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var handler = _host.CommandHandler<UpdateStockCommand>();
        await handler.HandleAsync(new UpdateStockCommand(product.Id, 4, StockAdjustment.Decrease), default);

        product.Stock.Should().Be(6);
    }

    [Fact]
    public async Task UpdateStock_ProductNotFound_ThrowsNotFound()
    {
        var productId = Guid.NewGuid();
        _host.Products.GetByIdAsync(productId, Arg.Any<CancellationToken>()).Returns((Product?)null);

        var handler = _host.CommandHandler<UpdateStockCommand>();
        await FluentActions.Awaiting(() =>
                handler.HandleAsync(new UpdateStockCommand(productId, 1, StockAdjustment.Increase), default))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task ActivateProduct_NotFound_Throws()
    {
        var handler = _host.CommandHandler<ActivateProductCommand>();
        await FluentActions.Awaiting(() => handler.HandleAsync(new ActivateProductCommand(Guid.NewGuid()), default))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task DeactivateProduct_HappyPath_DisablesAndSaves()
    {
        var product = TestFactories.SampleProduct();
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var handler = _host.CommandHandler<DeactivateProductCommand>();
        await handler.HandleAsync(new DeactivateProductCommand(product.Id), default);

        product.IsActive.Should().BeFalse();
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UploadProductImage_NotFound_DoesNotCallStorage()
    {
        var handler = _host.CommandHandler<UploadProductImageCommand, Uri>();
        var cmd = new UploadProductImageCommand(Guid.NewGuid(), Stream.Null, "img.jpg", "image/jpeg");

        await FluentActions.Awaiting(() => handler.HandleAsync(cmd, default))
            .Should().ThrowAsync<NotFoundException>();

        await _host.Storage.DidNotReceive().UploadAsync(
            Arg.Any<Stream>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UploadProductImage_HappyPath_CallsStorageAndReturnsUri()
    {
        var product = TestFactories.SampleProduct();
        var expectedUri = new Uri("https://blob.example/img.jpg");
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);
        _host.Storage.UploadAsync(
            Arg.Any<Stream>(), "img.jpg", "image/jpeg", Arg.Any<CancellationToken>()).Returns(expectedUri);

        var handler = _host.CommandHandler<UploadProductImageCommand, Uri>();
        var result = await handler.HandleAsync(
            new UploadProductImageCommand(product.Id, Stream.Null, "img.jpg", "image/jpeg"), default);

        result.Should().Be(expectedUri);
    }

    [Fact]
    public async Task GetProductById_NotFound_Throws()
    {
        var handler = _host.QueryHandler<GetProductByIdQuery, Store.Application.Products.Dtos.ProductDto>();
        await FluentActions.Awaiting(() => handler.HandleAsync(new GetProductByIdQuery(Guid.NewGuid()), default))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task GetProductById_HappyPath_ReturnsDto()
    {
        var product = TestFactories.SampleProduct(name: "Mouse Gamer", sku: "MOUSE-001", price: 100m, stock: 7);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var handler = _host.QueryHandler<GetProductByIdQuery, Store.Application.Products.Dtos.ProductDto>();
        var dto = await handler.HandleAsync(new GetProductByIdQuery(product.Id), default);

        dto.Id.Should().Be(product.Id);
        dto.Sku.Should().Be("MOUSE-001");
        dto.Price.Amount.Should().Be(100m);
        dto.Stock.Should().Be(7);
    }

    [Fact]
    public async Task ListProducts_DelegatesToRepoWithPagination()
    {
        _host.Products.ListAsync(Arg.Any<PaginationRequest>(), Arg.Any<CancellationToken>())
            .Returns(PagedResult<Product>.Empty(2, 5));

        var handler = _host.QueryHandler<ListProductsQuery, PagedResult<Store.Application.Products.Dtos.ProductSummaryDto>>();
        var result = await handler.HandleAsync(new ListProductsQuery(2, 5), default);

        result.Page.Should().Be(2);
        result.PageSize.Should().Be(5);
        await _host.Products.Received(1).ListAsync(
            Arg.Is<PaginationRequest>(p => p.Page == 2 && p.PageSize == 5),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SearchProducts_ForwardsFiltersToRepo()
    {
        var categoryId = Guid.NewGuid();
        _host.Products.SearchAsync(
            "mouse", categoryId, true, Arg.Any<PaginationRequest>(), Arg.Any<CancellationToken>())
            .Returns(PagedResult<Product>.Empty(1, 20));

        var handler = _host.QueryHandler<SearchProductsQuery, PagedResult<Store.Application.Products.Dtos.ProductSummaryDto>>();
        await handler.HandleAsync(new SearchProductsQuery("mouse", categoryId, true), default);

        await _host.Products.Received(1).SearchAsync(
            "mouse", categoryId, true,
            Arg.Is<PaginationRequest>(p => p.Page == 1 && p.PageSize == 20),
            Arg.Any<CancellationToken>());
    }
}
