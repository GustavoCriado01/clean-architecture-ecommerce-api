using Store.Application.Common;
using Store.Application.Wishlist.Commands;
using Store.Application.Wishlist.Dtos;
using Store.Application.Wishlist.Queries;
using Store.Domain.Customers;
using Store.Domain.Products;
using Store.UnitTests.Domain;

namespace Store.UnitTests.Application.Wishlist;

public sealed class WishlistHandlerTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task Toggle_NotFavorited_AddsAndReturnsTrue()
    {
        var customerId = Guid.NewGuid();
        var product = TestFactories.SampleProduct();
        _host.Wishlist.GetAsync(customerId, product.Id, Arg.Any<CancellationToken>()).Returns((CustomerWishlistItem?)null);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var handler = _host.CommandHandler<ToggleWishlistItemCommand, WishlistToggleResultDto>();
        var result = await handler.HandleAsync(new ToggleWishlistItemCommand(customerId, product.Id), default);

        result.IsFavorite.Should().BeTrue();
        _host.Wishlist.Received(1).Add(Arg.Is<CustomerWishlistItem>(w =>
            w.CustomerId == customerId && w.ProductId == product.Id));
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Toggle_AlreadyFavorited_RemovesAndReturnsFalse()
    {
        var customerId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var existing = new CustomerWishlistItem(customerId, productId, ApplicationTestHost.FixedUtcNow);
        _host.Wishlist.GetAsync(customerId, productId, Arg.Any<CancellationToken>()).Returns(existing);

        var handler = _host.CommandHandler<ToggleWishlistItemCommand, WishlistToggleResultDto>();
        var result = await handler.HandleAsync(new ToggleWishlistItemCommand(customerId, productId), default);

        result.IsFavorite.Should().BeFalse();
        _host.Wishlist.Received(1).Remove(existing);
        _host.Wishlist.DidNotReceive().Add(Arg.Any<CustomerWishlistItem>());
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Toggle_ProductNotFound_Throws()
    {
        var customerId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        _host.Wishlist.GetAsync(customerId, productId, Arg.Any<CancellationToken>()).Returns((CustomerWishlistItem?)null);
        _host.Products.GetByIdAsync(productId, Arg.Any<CancellationToken>()).Returns((Product?)null);

        var handler = _host.CommandHandler<ToggleWishlistItemCommand, WishlistToggleResultDto>();
        await FluentActions.Awaiting(() => handler.HandleAsync(new ToggleWishlistItemCommand(customerId, productId), default))
            .Should().ThrowAsync<NotFoundException>();

        await _host.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Add_NewFavorite_AddsAndSaves()
    {
        var customerId = Guid.NewGuid();
        var product = TestFactories.SampleProduct();
        _host.Wishlist.ExistsAsync(customerId, product.Id, Arg.Any<CancellationToken>()).Returns(false);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var handler = _host.CommandHandler<AddWishlistItemCommand>();
        await handler.HandleAsync(new AddWishlistItemCommand(customerId, product.Id), default);

        _host.Wishlist.Received(1).Add(Arg.Any<CustomerWishlistItem>());
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Add_Duplicate_DoesNothing()
    {
        var customerId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        _host.Wishlist.ExistsAsync(customerId, productId, Arg.Any<CancellationToken>()).Returns(true);

        var handler = _host.CommandHandler<AddWishlistItemCommand>();
        await handler.HandleAsync(new AddWishlistItemCommand(customerId, productId), default);

        _host.Wishlist.DidNotReceive().Add(Arg.Any<CustomerWishlistItem>());
        await _host.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Remove_Existing_RemovesAndSaves()
    {
        var customerId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var existing = new CustomerWishlistItem(customerId, productId, ApplicationTestHost.FixedUtcNow);
        _host.Wishlist.GetAsync(customerId, productId, Arg.Any<CancellationToken>()).Returns(existing);

        var handler = _host.CommandHandler<RemoveWishlistItemCommand>();
        await handler.HandleAsync(new RemoveWishlistItemCommand(customerId, productId), default);

        _host.Wishlist.Received(1).Remove(existing);
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Remove_NotFavorited_IsNoOp()
    {
        var customerId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        _host.Wishlist.GetAsync(customerId, productId, Arg.Any<CancellationToken>()).Returns((CustomerWishlistItem?)null);

        var handler = _host.CommandHandler<RemoveWishlistItemCommand>();
        await handler.HandleAsync(new RemoveWishlistItemCommand(customerId, productId), default);

        _host.Wishlist.DidNotReceive().Remove(Arg.Any<CustomerWishlistItem>());
        await _host.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Exists_DelegatesToRepository()
    {
        var customerId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        _host.Wishlist.ExistsAsync(customerId, productId, Arg.Any<CancellationToken>()).Returns(true);

        var handler = _host.QueryHandler<ExistsWishlistItemQuery, bool>();
        var exists = await handler.HandleAsync(new ExistsWishlistItemQuery(customerId, productId), default);

        exists.Should().BeTrue();
    }

    [Fact]
    public async Task ListIds_ReturnsRepositoryOrder()
    {
        var customerId = Guid.NewGuid();
        var ids = new List<Guid> { Guid.NewGuid(), Guid.NewGuid() };
        _host.Wishlist.ListProductIdsAsync(customerId, Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>)ids);

        var handler = _host.QueryHandler<ListWishlistIdsQuery, IReadOnlyList<Guid>>();
        var result = await handler.HandleAsync(new ListWishlistIdsQuery(customerId), default);

        result.Should().Equal(ids);
    }

    [Fact]
    public async Task Merge_UnionsNewIgnoresDuplicatesAndMissingProducts()
    {
        var customerId = Guid.NewGuid();
        var alreadyFav = TestFactories.SampleProduct(sku: "FAV-1");
        var newProduct = TestFactories.SampleProduct(sku: "NEW-1");
        var missing = Guid.NewGuid();

        _host.Wishlist
            .GetFavoritedProductIdsAsync(customerId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlySet<Guid>)new HashSet<Guid> { alreadyFav.Id });
        _host.Products.GetByIdAsync(newProduct.Id, Arg.Any<CancellationToken>()).Returns(newProduct);
        _host.Products.GetByIdAsync(missing, Arg.Any<CancellationToken>()).Returns((Product?)null);
        _host.Wishlist.ListProductIdsAsync(customerId, Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>)new List<Guid> { newProduct.Id, alreadyFav.Id });

        var handler = _host.CommandHandler<MergeWishlistCommand, IReadOnlyList<Guid>>();
        var result = await handler.HandleAsync(
            new MergeWishlistCommand(customerId, new[] { alreadyFav.Id, newProduct.Id, missing }), default);

        _host.Wishlist.Received(1).Add(Arg.Is<CustomerWishlistItem>(w => w.ProductId == newProduct.Id));
        _host.Wishlist.DidNotReceive().Add(Arg.Is<CustomerWishlistItem>(w => w.ProductId == alreadyFav.Id));
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        result.Should().Equal(new[] { newProduct.Id, alreadyFav.Id });
    }

    [Fact]
    public async Task Merge_EmptyLocal_DoesNotSave_ReturnsServerIds()
    {
        var customerId = Guid.NewGuid();
        _host.Wishlist.ListProductIdsAsync(customerId, Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>)new List<Guid>());

        var handler = _host.CommandHandler<MergeWishlistCommand, IReadOnlyList<Guid>>();
        var result = await handler.HandleAsync(new MergeWishlistCommand(customerId, Array.Empty<Guid>()), default);

        _host.Wishlist.DidNotReceive().Add(Arg.Any<CustomerWishlistItem>());
        await _host.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task List_MapsProductsAsFavorites()
    {
        var customerId = Guid.NewGuid();
        var product = TestFactories.SampleProduct(price: 30m, stock: 5);
        _host.Wishlist
            .ListProductsAsync(customerId, Arg.Any<PaginationRequest>(), Arg.Any<CancellationToken>())
            .Returns(new PagedResult<Product>(new[] { product }, 1, 20, 1));

        var handler = _host.QueryHandler<ListWishlistQuery, PagedResult<Store.Application.Products.Dtos.ProductSummaryDto>>();
        var result = await handler.HandleAsync(new ListWishlistQuery(customerId), default);

        result.TotalCount.Should().Be(1);
        result.Items.Should().ContainSingle(p => p.Id == product.Id && p.IsFavorite);
    }
}
