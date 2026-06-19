using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Idempotency;
using Store.Infrastructure.Persistence;

namespace Store.Infrastructure.Services.Resilience;

/// <summary>
/// Idempotência de requisição (ADR-040). Reivindica <c>(scope, key)</c> inserindo um
/// <see cref="IdempotencyRecord"/>; a unicidade no banco arbitra corridas — quem
/// perde a corrida (violação 23505) relê o vencedor e responde de forma idempotente.
/// </summary>
internal sealed class IdempotencyService : IIdempotencyService
{
    private readonly IIdempotencyRecordRepository _repo;
    private readonly StoreDbContext _db;
    private readonly IDateTimeProvider _clock;
    private readonly IdempotencyOptions _options;

    public IdempotencyService(
        IIdempotencyRecordRepository repo,
        StoreDbContext db,
        IDateTimeProvider clock,
        IOptions<IdempotencyOptions> options)
    {
        _repo = repo;
        _db = db;
        _clock = clock;
        _options = options.Value;
    }

    public async Task<IdempotencyBeginResult> BeginAsync(
        string scope, string key, string? requestHash, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var existing = await _repo.GetAsync(scope, key, cancellationToken);

        if (existing is not null && !existing.IsExpired(now) && existing.Status != IdempotencyStatus.Failed)
        {
            // Mesma key + payload diferente → conflito (409).
            if (requestHash is not null && existing.RequestHash is not null
                && !string.Equals(existing.RequestHash, requestHash, StringComparison.Ordinal))
                throw new IdempotencyConflictException();

            if (existing.Status == IdempotencyStatus.Completed && existing.ResponseReferenceId is { } refId)
                return new IdempotencyBeginResult(
                    IdempotencyOutcome.AlreadyCompleted, existing.ResponseReferenceType, refId);

            return new IdempotencyBeginResult(IdempotencyOutcome.InProgress);
        }

        // Expirado ou falho: libera a linha para reivindicar de novo.
        if (existing is not null)
        {
            _repo.Remove(existing);
            await _db.SaveChangesAsync(cancellationToken);
        }

        var record = new IdempotencyRecord(scope, key, requestHash, now, _options.Ttl);
        _repo.Add(record);
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
            return new IdempotencyBeginResult(IdempotencyOutcome.Started);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            // Corrida: outro request reivindicou primeiro. Relê o vencedor.
            _db.Entry(record).State = EntityState.Detached;
            var winner = await _repo.GetAsync(scope, key, cancellationToken);
            if (winner is { Status: IdempotencyStatus.Completed, ResponseReferenceId: { } rid })
                return new IdempotencyBeginResult(
                    IdempotencyOutcome.AlreadyCompleted, winner.ResponseReferenceType, rid);
            return new IdempotencyBeginResult(IdempotencyOutcome.InProgress);
        }
    }

    public async Task CompleteAsync(
        string scope, string key, string referenceType, Guid referenceId, CancellationToken cancellationToken)
    {
        var record = await _repo.GetAsync(scope, key, cancellationToken);
        if (record is null) return;
        record.MarkCompleted(referenceType, referenceId, _clock.UtcNow);
        _repo.Update(record);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task FailAsync(string scope, string key, CancellationToken cancellationToken)
    {
        var record = await _repo.GetAsync(scope, key, cancellationToken);
        if (record is null) return;
        record.MarkFailed(_clock.UtcNow);
        _repo.Update(record);
        await _db.SaveChangesAsync(cancellationToken);
    }

    internal static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
