using Azure.Storage.Blobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Infrastructure.Options;
using Store.Infrastructure.Persistence;
using Store.Infrastructure.Persistence.Repositories;
using Store.Infrastructure.Services;
using Store.Infrastructure.Services.Payments;
using Store.Infrastructure.Services.Shipping;
using Store.Infrastructure.Services.Storage;
using Store.Infrastructure.Services.ZipCode;

namespace Store.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Connection string 'DefaultConnection' não configurada.");

        services.AddDbContext<StoreDbContext>(options =>
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsAssembly(typeof(StoreDbContext).Assembly.FullName)));

        services.AddScoped<IUnitOfWork, UnitOfWork>();

        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<ICartRepository, CartRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<ICouponRepository, CouponRepository>();

        services.AddOptions<ViaCepOptions>()
            .Bind(configuration.GetSection(ViaCepOptions.SectionName));
        services.AddOptions<ShippingOptions>()
            .Bind(configuration.GetSection(ShippingOptions.SectionName));
        services.AddOptions<PaymentGatewayOptions>()
            .Bind(configuration.GetSection(PaymentGatewayOptions.SectionName));
        services.AddOptions<StorageOptions>()
            .Bind(configuration.GetSection(StorageOptions.SectionName));

        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();

        services.AddHttpClient<IZipCodeService, ViaCepZipCodeService>((sp, client) =>
        {
            var opt = sp.GetRequiredService<IOptions<ViaCepOptions>>().Value;
            client.BaseAddress = new Uri(opt.BaseUrl.EndsWith('/') ? opt.BaseUrl : opt.BaseUrl + "/");
            client.Timeout = TimeSpan.FromSeconds(Math.Max(1, opt.TimeoutSeconds));
        });

        services.AddSingleton<IShippingService, ConfigurableShippingService>();
        services.AddSingleton<IPaymentGateway, FakePaymentGateway>();

        RegisterFileStorage(services, configuration);

        return services;
    }

    public static IHealthChecksBuilder AddInfrastructureHealthChecks(this IHealthChecksBuilder builder) =>
        builder.AddCheck<LocalStorageHealthCheck>(
            name: "storage-local",
            tags: new[] { "ready", "storage" });

    private static void RegisterFileStorage(IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(StorageOptions.SectionName);
        var provider = section.GetValue<StorageProvider?>(nameof(StorageOptions.Provider))
            ?? StorageProvider.Local;

        if (provider == StorageProvider.AzureBlob)
        {
            var connection = section.GetValue<string>(nameof(StorageOptions.AzureConnectionString));
            if (string.IsNullOrWhiteSpace(connection))
                throw new InvalidOperationException(
                    "Storage:Provider=AzureBlob exige Storage:AzureConnectionString.");

            services.AddSingleton(_ => new BlobServiceClient(connection));
            services.AddSingleton<IFileStorageService, AzureBlobFileStorageService>();
        }
        else
        {
            services.AddSingleton<IFileStorageService, LocalFileStorageService>();
        }
    }
}
