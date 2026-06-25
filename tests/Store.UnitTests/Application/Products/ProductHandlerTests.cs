using FluentValidation;
using Store.Application.Common;
using Store.Application.Products.Commands;
using Store.Application.Products.Queries;
using Store.Domain.Categories;
using Store.Domain.Exceptions;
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
        var cmd = new UpdateProductCommand(productId, "Mouse", "desc", "MOUSE-001", 20m, "BRL", null, Guid.NewGuid());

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
        var cmd = new UpdateProductCommand(product.Id, "Mouse Pro", "novo desc", product.Sku.Value, 60m, "BRL", null, newCategoryId);

        await handler.HandleAsync(cmd, default);

        product.Name.Should().Be("Mouse Pro");
        product.CategoryId.Should().Be(newCategoryId);
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateProduct_ChangeSkuToExisting_ThrowsValidation()
    {
        // SKU é único: editar para um SKU já usado por OUTRO produto é bloqueado.
        var product = TestFactories.SampleProduct();
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);
        _host.Products.ExistsBySkuAsync("SKU-DUP", Arg.Any<CancellationToken>()).Returns(true);

        var handler = _host.CommandHandler<UpdateProductCommand>();
        var cmd = new UpdateProductCommand(product.Id, product.Name, "desc", "SKU-DUP", 20m, "BRL", null, product.CategoryId);

        await FluentActions.Awaiting(() => handler.HandleAsync(cmd, default))
            .Should().ThrowAsync<ValidationException>().WithMessage("*SKU-DUP*");
        await _host.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateProduct_KeepingSameSku_DoesNotCheckUniqueness_Succeeds()
    {
        // Manter o próprio SKU é no-op: não consulta unicidade nem falha.
        var product = TestFactories.SampleProduct();
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var handler = _host.CommandHandler<UpdateProductCommand>();
        var cmd = new UpdateProductCommand(product.Id, "Nome Atualizado", "desc", product.Sku.Value, 30m, "BRL", null, product.CategoryId);

        await handler.HandleAsync(cmd, default);

        product.Name.Should().Be("Nome Atualizado");
        await _host.Products.DidNotReceive().ExistsBySkuAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RestoreProduct_SkuInUseByAnother_Throws()
    {
        var product = TestFactories.SampleProduct();
        product.SoftDelete(Guid.NewGuid(), "motivo", ApplicationTestHost.FixedUtcNow.AddDays(-1));
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);
        _host.Products.ExistsBySkuAsync(product.Sku.Value, Arg.Any<CancellationToken>()).Returns(true);

        var handler = _host.CommandHandler<RestoreProductCommand>();

        await FluentActions.Awaiting(() => handler.HandleAsync(new RestoreProductCommand(product.Id), default))
            .Should().ThrowAsync<BusinessRuleException>().WithMessage("*já está em uso*");
        product.IsDeleted.Should().BeTrue();
        await _host.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RestoreProduct_HappyPath_RestoresAndSaves()
    {
        var product = TestFactories.SampleProduct();
        product.SoftDelete(Guid.NewGuid(), "motivo", ApplicationTestHost.FixedUtcNow.AddDays(-1));
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);
        _host.Products.ExistsBySkuAsync(product.Sku.Value, Arg.Any<CancellationToken>()).Returns(false);

        var handler = _host.CommandHandler<RestoreProductCommand>();
        await handler.HandleAsync(new RestoreProductCommand(product.Id), default);

        product.IsDeleted.Should().BeFalse();
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateStock_Increase_CallsRepoAndSaves()
    {
        var product = TestFactories.SampleProduct(stock: 5);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var handler = _host.CommandHandler<UpdateStockCommand>();
        await handler.HandleAsync(new UpdateStockCommand(product.Id, 3, StockAdjustment.Increase, "Entrada de mercadoria"), default);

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
        await handler.HandleAsync(new UpdateStockCommand(product.Id, 4, StockAdjustment.Decrease, "Correção de inventário"), default);

        product.Stock.Should().Be(6);
    }

    // ADR-044 — proteção contra erro humano no ajuste manual de estoque.

    [Fact]
    public async Task UpdateStock_LargeDecrease_WithoutConfirmation_Throws()
    {
        // 5 de 10 = 50% → saída grande, exige confirmação reforçada.
        var product = TestFactories.SampleProduct(stock: 10);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var handler = _host.CommandHandler<UpdateStockCommand>();
        var act = () => handler.HandleAsync(
            new UpdateStockCommand(product.Id, 5, StockAdjustment.Decrease, "Inventário"), default);

        (await act.Should().ThrowAsync<BusinessRuleException>())
            .Which.Code.Should().Be(BusinessRuleCodes.StockLargeDecreaseConfirmation);
        product.Stock.Should().Be(10); // não alterado
        await _host.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateStock_LargeDecrease_WithConfirmation_Succeeds()
    {
        var product = TestFactories.SampleProduct(stock: 10);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var handler = _host.CommandHandler<UpdateStockCommand>();
        await handler.HandleAsync(
            new UpdateStockCommand(product.Id, 10, StockAdjustment.Decrease, "Inventário", ConfirmLargeDecrease: true),
            default);

        product.Stock.Should().Be(0);
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateStock_DecreaseBelowZero_IsBlocked()
    {
        var product = TestFactories.SampleProduct(stock: 2);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var handler = _host.CommandHandler<UpdateStockCommand>();
        // ConfirmLargeDecrease=true para passar pela confirmação e atingir a regra de negativo.
        var act = () => handler.HandleAsync(
            new UpdateStockCommand(product.Id, 5, StockAdjustment.Decrease, "Inventário", ConfirmLargeDecrease: true),
            default);

        await act.Should().ThrowAsync<InsufficientStockException>();
        product.Stock.Should().Be(2);
    }

    [Fact]
    public async Task UpdateStock_ExpectedCurrentStockMismatch_ThrowsConflict()
    {
        var product = TestFactories.SampleProduct(stock: 10);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var handler = _host.CommandHandler<UpdateStockCommand>();
        var act = () => handler.HandleAsync(
            new UpdateStockCommand(product.Id, 1, StockAdjustment.Increase, "Entrada", ExpectedCurrentStock: 7),
            default);

        (await act.Should().ThrowAsync<BusinessRuleException>())
            .Which.Code.Should().Be(BusinessRuleCodes.StockConflict);
    }

    [Fact]
    public async Task UpdateStock_ZeroQuantity_FailsValidation()
    {
        var product = TestFactories.SampleProduct(stock: 10);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var handler = _host.CommandHandler<UpdateStockCommand>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new UpdateStockCommand(product.Id, 0, StockAdjustment.Increase, "Entrada"), default))
            .Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task UpdateStock_EmptyReason_FailsValidation()
    {
        var product = TestFactories.SampleProduct(stock: 10);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var handler = _host.CommandHandler<UpdateStockCommand>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new UpdateStockCommand(product.Id, 1, StockAdjustment.Increase, "   "), default))
            .Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task UpdateStock_Adjustment_RecordsMovementAndAudit()
    {
        var product = TestFactories.SampleProduct(stock: 5);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var handler = _host.CommandHandler<UpdateStockCommand>();
        await handler.HandleAsync(
            new UpdateStockCommand(product.Id, 3, StockAdjustment.Increase, "Entrada de mercadoria"), default);

        _host.Movements.Received(1).Add(Arg.Is<Store.Domain.Inventory.InventoryMovement>(
            m => m.MovementType == Store.Domain.Inventory.MovementType.ManualAdjustment));
    }

    [Fact]
    public async Task UpdateStock_ProductNotFound_ThrowsNotFound()
    {
        var productId = Guid.NewGuid();
        _host.Products.GetByIdAsync(productId, Arg.Any<CancellationToken>()).Returns((Product?)null);

        var handler = _host.CommandHandler<UpdateStockCommand>();
        await FluentActions.Awaiting(() =>
                handler.HandleAsync(new UpdateStockCommand(productId, 1, StockAdjustment.Increase, "motivo"), default))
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
    public async Task AddProductImage_NotFound_DoesNotCallStorage()
    {
        var handler = _host.CommandHandler<AddProductImageCommand, Store.Application.Products.Dtos.ProductImageDto>();
        var cmd = new AddProductImageCommand(Guid.NewGuid(), new MemoryStream(new byte[8]), "img.jpg", "image/jpeg");

        await FluentActions.Awaiting(() => handler.HandleAsync(cmd, default))
            .Should().ThrowAsync<NotFoundException>();

        await _host.Storage.DidNotReceive().UploadAsync(
            Arg.Any<Store.Application.Abstractions.Services.FileStorageUpload>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AddProductImage_HappyPath_OptimizesUploadsAndPersists()
    {
        var product = TestFactories.SampleProduct();
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        _host.ImageProcessor
            .ProcessAsync(Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .Returns(new Store.Application.Abstractions.Services.ProcessedImage
            {
                Original = new MemoryStream(new byte[16]),
                Thumbnail = new MemoryStream(new byte[4]),
            });
        _host.Storage
            .UploadAsync(Arg.Any<Store.Application.Abstractions.Services.FileStorageUpload>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                var up = ci.Arg<Store.Application.Abstractions.Services.FileStorageUpload>();
                return new Store.Application.Abstractions.Services.FileStorageResult(
                    up.StorageKey, $"https://cdn.example/{up.StorageKey}", up.ContentType, 16);
            });
        _host.Storage.GetPublicUrl(Arg.Any<string>()).Returns(ci => $"https://cdn.example/{ci.Arg<string>()}");

        var handler = _host.CommandHandler<AddProductImageCommand, Store.Application.Products.Dtos.ProductImageDto>();
        var result = await handler.HandleAsync(
            new AddProductImageCommand(product.Id, new MemoryStream(new byte[16]), "img.jpg", "image/jpeg"), default);

        result.IsMain.Should().BeTrue();
        result.ContentType.Should().Be("image/webp");
        result.Url.Should().StartWith("https://cdn.example/product-images/");
        product.Images.Should().HaveCount(1);
        // Original + thumbnail = 2 uploads.
        await _host.Storage.Received(2).UploadAsync(
            Arg.Any<Store.Application.Abstractions.Services.FileStorageUpload>(), Arg.Any<CancellationToken>());
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemoveProductImage_DeletesOriginalAndThumbnailFromStorage()
    {
        var product = TestFactories.SampleProduct();
        var image = product.AddImage(
            Guid.NewGuid(),
            $"product-images/{product.Id}/img.webp",
            "https://cdn/img.webp",
            "https://cdn/img-thumb.webp",
            "alt",
            "image/webp",
            10,
            ApplicationTestHost.FixedUtcNow);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var handler = _host.CommandHandler<RemoveProductImageCommand>();
        await handler.HandleAsync(new RemoveProductImageCommand(product.Id, image.Id), default);

        product.Images.Should().BeEmpty();
        await _host.Storage.Received(2).DeleteAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetMainProductImage_SwitchesMainAndPersists()
    {
        var product = TestFactories.SampleProduct();
        var first = product.AddImage(Guid.NewGuid(), "k1", "u1", "t1", "", "image/webp", 1, ApplicationTestHost.FixedUtcNow);
        var second = product.AddImage(Guid.NewGuid(), "k2", "u2", "t2", "", "image/webp", 1, ApplicationTestHost.FixedUtcNow);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var handler = _host.CommandHandler<SetMainProductImageCommand>();
        await handler.HandleAsync(new SetMainProductImageCommand(product.Id, second.Id), default);

        first.IsMain.Should().BeFalse();
        second.IsMain.Should().BeTrue();
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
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
