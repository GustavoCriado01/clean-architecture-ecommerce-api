using FluentValidation.TestHelper;
using Store.Application.Products.Commands;

namespace Store.UnitTests.Application.Products;

public sealed class ProductValidatorTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task CreateProduct_Valid_Passes()
    {
        var validator = _host.Validator<CreateProductCommand>();
        var cmd = new CreateProductCommand("Mouse Gamer", "desc", "SKU-1", 10m, "BRL", 5, Guid.NewGuid());

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task CreateProduct_EmptyName_Fails()
    {
        var validator = _host.Validator<CreateProductCommand>();
        var cmd = new CreateProductCommand("", "desc", "SKU-1", 10m, "BRL", 5, Guid.NewGuid());

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task CreateProduct_ShortName_Fails()
    {
        var validator = _host.Validator<CreateProductCommand>();
        var cmd = new CreateProductCommand("AB", "desc", "SKU-1", 10m, "BRL", 5, Guid.NewGuid());

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task CreateProduct_NegativePrice_Fails()
    {
        var validator = _host.Validator<CreateProductCommand>();
        var cmd = new CreateProductCommand("Mouse Gamer", "desc", "SKU-1", -1m, "BRL", 5, Guid.NewGuid());

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldHaveValidationErrorFor(x => x.Price);
    }

    [Fact]
    public async Task CreateProduct_NegativeStock_Fails()
    {
        var validator = _host.Validator<CreateProductCommand>();
        var cmd = new CreateProductCommand("Mouse Gamer", "desc", "SKU-1", 10m, "BRL", -1, Guid.NewGuid());

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldHaveValidationErrorFor(x => x.Stock);
    }

    [Fact]
    public async Task CreateProduct_BadCurrency_Fails()
    {
        var validator = _host.Validator<CreateProductCommand>();
        var cmd = new CreateProductCommand("Mouse Gamer", "desc", "SKU-1", 10m, "BR", 5, Guid.NewGuid());

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldHaveValidationErrorFor(x => x.Currency);
    }

    [Fact]
    public async Task CreateProduct_EmptyCategory_Fails()
    {
        var validator = _host.Validator<CreateProductCommand>();
        var cmd = new CreateProductCommand("Mouse Gamer", "desc", "SKU-1", 10m, "BRL", 5, Guid.Empty);

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldHaveValidationErrorFor(x => x.CategoryId);
    }

    [Fact]
    public async Task UpdateProduct_Valid_Passes()
    {
        var validator = _host.Validator<UpdateProductCommand>();
        var cmd = new UpdateProductCommand(Guid.NewGuid(), "Nome Atualizado", "desc", "MOUSE-001", 20m, "BRL", null, Guid.NewGuid());

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task UpdateProduct_NegativePromotionalPrice_Fails()
    {
        var validator = _host.Validator<UpdateProductCommand>();
        var cmd = new UpdateProductCommand(Guid.NewGuid(), "Nome", "desc", "MOUSE-001", 20m, "BRL", -1m, Guid.NewGuid());

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldHaveValidationErrorFor(x => x.PromotionalPrice);
    }

    [Fact]
    public async Task UpdateStock_ZeroQuantity_Fails()
    {
        var validator = _host.Validator<UpdateStockCommand>();
        var cmd = new UpdateStockCommand(Guid.NewGuid(), 0, StockAdjustment.Increase, "motivo");

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldHaveValidationErrorFor(x => x.Quantity);
    }

    [Fact]
    public async Task UpdateStock_Valid_Passes()
    {
        var validator = _host.Validator<UpdateStockCommand>();
        var cmd = new UpdateStockCommand(Guid.NewGuid(), 5, StockAdjustment.Decrease, "motivo");

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task UpdateStock_WithoutReason_Fails()
    {
        var validator = _host.Validator<UpdateStockCommand>();
        var cmd = new UpdateStockCommand(Guid.NewGuid(), 5, StockAdjustment.Increase, "");

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldHaveValidationErrorFor(x => x.Reason);
    }

    [Theory]
    [InlineData("image/jpeg", true)]
    [InlineData("image/jpg", true)]
    [InlineData("image/png", true)]
    [InlineData("image/webp", true)]
    [InlineData("image/gif", false)]
    [InlineData("application/pdf", false)]
    public async Task AddProductImage_ValidatesContentType(string contentType, bool isValid)
    {
        var validator = _host.Validator<AddProductImageCommand>();
        var cmd = new AddProductImageCommand(Guid.NewGuid(), new MemoryStream(new byte[8]), "foto.jpg", contentType);

        var result = await validator.TestValidateAsync(cmd);

        if (isValid)
            result.ShouldNotHaveValidationErrorFor(x => x.ContentType);
        else
            result.ShouldHaveValidationErrorFor(x => x.ContentType);
    }

    [Fact]
    public async Task AddProductImage_RejectsEmptyFile()
    {
        var validator = _host.Validator<AddProductImageCommand>();
        var cmd = new AddProductImageCommand(Guid.NewGuid(), new MemoryStream(Array.Empty<byte>()), "foto.jpg", "image/png");

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldHaveValidationErrorFor(x => x.Content);
    }

    [Fact]
    public async Task AddProductImage_RejectsOversizedFile()
    {
        var validator = _host.Validator<AddProductImageCommand>();
        // StorageUploadOptions default = 15 MB; 16 MB deve falhar.
        var big = new MemoryStream(new byte[16 * 1024 * 1024]);
        var cmd = new AddProductImageCommand(Guid.NewGuid(), big, "foto.jpg", "image/png");

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldHaveValidationErrorFor(x => x.Content);
    }
}
