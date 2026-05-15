using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Store.Application;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;

namespace Store.UnitTests.Application._Infra;

internal sealed class ApplicationTestHost : IDisposable
{
    public static readonly DateTime FixedUtcNow = new(2026, 5, 11, 12, 0, 0, DateTimeKind.Utc);

    private readonly ServiceProvider _provider;

    public IProductRepository Products { get; }
    public ICategoryRepository Categories { get; }
    public ICustomerRepository Customers { get; }
    public ICartRepository Carts { get; }
    public IOrderRepository Orders { get; }
    public IPaymentRepository Payments { get; }
    public ICouponRepository Coupons { get; }
    public IUnitOfWork UnitOfWork { get; }
    public ICurrentUserService CurrentUser { get; }
    public IDateTimeProvider Clock { get; }
    public IFileStorageService Storage { get; }
    public IPaymentGateway PaymentGateway { get; }
    public IShippingService Shipping { get; }
    public IZipCodeService ZipCode { get; }

    public ApplicationTestHost()
    {
        Products = Substitute.For<IProductRepository>();
        Categories = Substitute.For<ICategoryRepository>();
        Customers = Substitute.For<ICustomerRepository>();
        Carts = Substitute.For<ICartRepository>();
        Orders = Substitute.For<IOrderRepository>();
        Payments = Substitute.For<IPaymentRepository>();
        Coupons = Substitute.For<ICouponRepository>();
        UnitOfWork = Substitute.For<IUnitOfWork>();
        CurrentUser = Substitute.For<ICurrentUserService>();
        Clock = Substitute.For<IDateTimeProvider>();
        Clock.UtcNow.Returns(FixedUtcNow);
        Clock.OffsetUtcNow.Returns(new DateTimeOffset(FixedUtcNow));
        Storage = Substitute.For<IFileStorageService>();
        PaymentGateway = Substitute.For<IPaymentGateway>();
        Shipping = Substitute.For<IShippingService>();
        ZipCode = Substitute.For<IZipCodeService>();

        var services = new ServiceCollection();
        services.AddSingleton(Products);
        services.AddSingleton(Categories);
        services.AddSingleton(Customers);
        services.AddSingleton(Carts);
        services.AddSingleton(Orders);
        services.AddSingleton(Payments);
        services.AddSingleton(Coupons);
        services.AddSingleton(UnitOfWork);
        services.AddSingleton(CurrentUser);
        services.AddSingleton(Clock);
        services.AddSingleton(Storage);
        services.AddSingleton(PaymentGateway);
        services.AddSingleton(Shipping);
        services.AddSingleton(ZipCode);

        services.AddApplication();

        _provider = services.BuildServiceProvider();
    }

    public ICommandHandler<TCommand> CommandHandler<TCommand>() where TCommand : ICommand
        => _provider.GetRequiredService<ICommandHandler<TCommand>>();

    public ICommandHandler<TCommand, TResponse> CommandHandler<TCommand, TResponse>() where TCommand : ICommand<TResponse>
        => _provider.GetRequiredService<ICommandHandler<TCommand, TResponse>>();

    public IQueryHandler<TQuery, TResponse> QueryHandler<TQuery, TResponse>() where TQuery : IQuery<TResponse>
        => _provider.GetRequiredService<IQueryHandler<TQuery, TResponse>>();

    public IValidator<T> Validator<T>() => _provider.GetRequiredService<IValidator<T>>();

    public void Dispose() => _provider.Dispose();
}
