using Store.Application.Categories.Commands;
using Store.Domain.Products;
using static Store.UnitTests.Domain.TestFactories;

namespace Store.UnitTests.Application.Categories;

public sealed class CategoryHandlerTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    // BUGFIX SPRINT — bug 1: desativar categoria propaga para produtos.
    [Fact]
    public async Task Deactivate_DeactivatesAllActiveProductsInCategory()
    {
        var category = SampleCategory();
        var p1 = SampleProduct(name: "Produto 1", sku: "PROD-1", categoryId: category.Id);
        var p2 = SampleProduct(name: "Produto 2", sku: "PROD-2", categoryId: category.Id);
        p2.Deactivate(); // já estava inativo — não deve voltar a "ativo"

        _host.Categories
            .GetByIdAsync(category.Id, Arg.Any<CancellationToken>())
            .Returns(category);
        _host.Products
            .ListByCategoryAsync(category.Id, Arg.Any<CancellationToken>())
            .Returns(new List<Product> { p1, p2 });

        var handler = _host.CommandHandler<DeactivateCategoryCommand>();
        await handler.HandleAsync(new DeactivateCategoryCommand(category.Id), default);

        category.IsActive.Should().BeFalse();
        p1.IsActive.Should().BeFalse();
        p2.IsActive.Should().BeFalse();

        _host.Categories.Received(1).Update(category);
        _host.Products.Received(1).Update(p1); // p2 já era inativo: sem update
        _host.Products.DidNotReceive().Update(p2);
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // BUGFIX SPRINT — bug 1: ativar categoria propaga para produtos inativos.
    [Fact]
    public async Task Activate_ReactivatesOnlyInactiveProductsInCategory()
    {
        var category = SampleCategory();
        category.Deactivate();
        var inactive = SampleProduct(name: "Produto 1", sku: "PROD-1", categoryId: category.Id);
        inactive.Deactivate();
        var active = SampleProduct(name: "Produto 2", sku: "PROD-2", categoryId: category.Id);

        _host.Categories
            .GetByIdAsync(category.Id, Arg.Any<CancellationToken>())
            .Returns(category);
        _host.Products
            .ListByCategoryAsync(category.Id, Arg.Any<CancellationToken>())
            .Returns(new List<Product> { inactive, active });

        var handler = _host.CommandHandler<ActivateCategoryCommand>();
        await handler.HandleAsync(new ActivateCategoryCommand(category.Id), default);

        category.IsActive.Should().BeTrue();
        inactive.IsActive.Should().BeTrue();
        active.IsActive.Should().BeTrue();

        _host.Categories.Received(1).Update(category);
        _host.Products.Received(1).Update(inactive); // só o inativo recebe update
        _host.Products.DidNotReceive().Update(active);
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Deactivate_CategoryWithoutProducts_StillSucceeds()
    {
        var category = SampleCategory();
        _host.Categories
            .GetByIdAsync(category.Id, Arg.Any<CancellationToken>())
            .Returns(category);
        _host.Products
            .ListByCategoryAsync(category.Id, Arg.Any<CancellationToken>())
            .Returns(new List<Product>());

        var handler = _host.CommandHandler<DeactivateCategoryCommand>();
        await handler.HandleAsync(new DeactivateCategoryCommand(category.Id), default);

        category.IsActive.Should().BeFalse();
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
