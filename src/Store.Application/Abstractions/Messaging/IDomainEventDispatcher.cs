using Store.Domain.Common;

namespace Store.Application.Abstractions.Messaging;

/// <summary>
/// Despacha eventos de domínio acumulados nos agregados antes do
/// <c>UnitOfWork.SaveChangesAsync</c> commitar. Implementação roda in-process
/// e procura por <see cref="IDomainEventHandler{TEvent}"/> registrados no
/// container.
/// </summary>
public interface IDomainEventDispatcher
{
    Task DispatchAsync(IEnumerable<IDomainEvent> events, CancellationToken cancellationToken);
}

/// <summary>
/// Handler para um tipo específico de <see cref="IDomainEvent"/>.
/// Múltiplos handlers podem responder ao mesmo evento.
/// </summary>
public interface IDomainEventHandler<in TEvent> where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken);
}
