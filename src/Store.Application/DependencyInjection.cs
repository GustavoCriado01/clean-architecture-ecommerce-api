using FluentValidation;
using Mapster;
using Microsoft.Extensions.DependencyInjection;
using Store.Application.Abstractions.Messaging;

namespace Store.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        TypeAdapterConfig.GlobalSettings.Scan(assembly);

        RegisterHandlers(services, assembly);

        return services;
    }

    private static void RegisterHandlers(IServiceCollection services, System.Reflection.Assembly assembly)
    {
        var openInterfaces = new[]
        {
            typeof(ICommandHandler<>),
            typeof(ICommandHandler<,>),
            typeof(IQueryHandler<,>),
        };

        var implementations = assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .ToArray();

        foreach (var implementation in implementations)
        {
            var handlerInterfaces = implementation.GetInterfaces()
                .Where(i => i.IsGenericType && openInterfaces.Contains(i.GetGenericTypeDefinition()));

            foreach (var handlerInterface in handlerInterfaces)
                services.AddScoped(handlerInterface, implementation);
        }
    }
}
