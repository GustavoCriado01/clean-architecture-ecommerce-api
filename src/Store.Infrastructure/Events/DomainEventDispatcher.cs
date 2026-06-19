using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Store.Application.Abstractions.Messaging;
using Store.Domain.Common;

namespace Store.Infrastructure.Events;

/// <summary>
/// Despacha eventos de domínio in-process. Para cada evento, resolve todos os
/// <c>IDomainEventHandler&lt;TEvent&gt;</c> registrados e invoca em sequência.
/// Handlers rodam dentro da mesma transação do UnitOfWork — se um lançar, a
/// transação é abortada. Handlers que fazem I/O externo (e-mail) devem
/// engolir a própria exceção e apenas logar, para não afetar a persistência.
/// </summary>
internal sealed class DomainEventDispatcher : IDomainEventDispatcher
{
    private readonly IServiceProvider _services;
    private readonly ILogger<DomainEventDispatcher> _logger;

    public DomainEventDispatcher(IServiceProvider services, ILogger<DomainEventDispatcher> logger)
    {
        _services = services;
        _logger = logger;
    }

    public async Task DispatchAsync(IEnumerable<IDomainEvent> events, CancellationToken cancellationToken)
    {
        foreach (var @event in events)
        {
            var handlerType = typeof(IDomainEventHandler<>).MakeGenericType(@event.GetType());
            var handlers = (IEnumerable<object>)_services.GetServices(handlerType);

            foreach (var handler in handlers)
            {
                if (handler is null) continue;
                var method = handlerType.GetMethod(nameof(IDomainEventHandler<IDomainEvent>.HandleAsync))!;
                var task = (Task)method.Invoke(handler, new object[] { @event, cancellationToken })!;
                try
                {
                    await task.ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Handler {Handler} falhou ao processar evento {Event}.",
                        handler.GetType().Name,
                        @event.GetType().Name);
                    throw;
                }
            }
        }
    }
}
