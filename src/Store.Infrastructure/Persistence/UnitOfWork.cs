using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Common;

namespace Store.Infrastructure.Persistence;

internal sealed class UnitOfWork : IUnitOfWork
{
    private readonly StoreDbContext _db;
    private readonly IDomainEventDispatcher _dispatcher;

    public UnitOfWork(StoreDbContext db, IDomainEventDispatcher dispatcher)
    {
        _db = db;
        _dispatcher = dispatcher;
    }

    public async Task<T> ExecuteInTransactionAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken)
    {
        // Reusa a transação ambiente se já houver uma (chamadas aninhadas).
        if (_db.Database.CurrentTransaction is not null)
            return await operation(cancellationToken).ConfigureAwait(false);

        await using var transaction = await _db.Database
            .BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var result = await operation(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return result;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    public void DiscardChanges() => _db.ChangeTracker.Clear();

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken)
    {
        // Snapshot domain events das entidades alteradas/inseridas antes do
        // SaveChanges. Os handlers podem incluir novas mudanças no DbContext
        // (ex: gravar OrderStatusHistory), por isso o flush vem depois.
        var entities = _db.ChangeTracker
            .Entries<Entity>()
            .Select(e => e.Entity)
            .Where(e => e.DomainEvents.Count > 0)
            .ToList();

        var events = entities.SelectMany(e => e.DomainEvents).ToList();
        foreach (var e in entities) e.ClearDomainEvents();

        if (events.Count > 0)
            await _dispatcher.DispatchAsync(events, cancellationToken).ConfigureAwait(false);

        return await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
