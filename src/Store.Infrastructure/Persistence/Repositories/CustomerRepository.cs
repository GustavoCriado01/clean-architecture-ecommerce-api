using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Customers;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class CustomerRepository : ICustomerRepository
{
    private readonly StoreDbContext _db;

    public CustomerRepository(StoreDbContext db)
    {
        _db = db;
    }

    public Task<Customer?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Customers.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<Customer?> GetByEmailAsync(string email, CancellationToken cancellationToken)
    {
        var target = new Store.Domain.ValueObjects.Email(email);
        return _db.Customers
            .FirstOrDefaultAsync(c => c.Email == target, cancellationToken);
    }

    public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken)
    {
        var target = new Store.Domain.ValueObjects.Email(email);
        // Delete lógico (ADR-038): e-mail de cliente removido pode ser recadastrado.
        return _db.Customers
            .AnyAsync(c => c.Email == target && !c.IsDeleted, cancellationToken);
    }

    public async Task<PagedResult<CustomerSearchProjection>> SearchAsync(
        string? search,
        SoftDeleteScope scope,
        PaginationRequest pagination,
        CancellationToken cancellationToken)
    {
        var query = scope switch
        {
            SoftDeleteScope.NotDeleted => _db.Customers.Where(c => !c.IsDeleted),
            SoftDeleteScope.OnlyDeleted => _db.Customers.Where(c => c.IsDeleted),
            _ => _db.Customers.AsQueryable(),
        };

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim()}%";
            // Name maps to a plain column so ILIKE traduz direto. Email é
            // value object com ValueConverter — o EF não consegue traduzir
            // ILIKE contra a propriedade fortemente tipada. Resolvemos os
            // IDs por SQL bruto contra a coluna raw e combinamos com OR no
            // WHERE final.
            var idsByEmail = await _db.Database
                .SqlQuery<Guid>(
                    $"SELECT \"Id\" FROM \"Customers\" WHERE \"Email\" ILIKE {pattern}")
                .ToListAsync(cancellationToken);

            query = query.Where(c =>
                EF.Functions.ILike(c.Name, pattern) ||
                idsByEmail.Contains(c.Id));
        }

        var total = await query.LongCountAsync(cancellationToken);

        // Projection includes orders count via a correlated subquery —
        // single roundtrip, no N+1.
        var rows = await query
            .OrderBy(c => c.Name)
            .Skip(pagination.Skip)
            .Take(pagination.Take)
            .Select(c => new CustomerSearchProjection(
                c,
                _db.Orders.Count(o => o.CustomerId == c.Id)))
            .ToListAsync(cancellationToken);

        return new PagedResult<CustomerSearchProjection>(rows, pagination.Page, pagination.Take, total);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetNamesByIdsAsync(
        IEnumerable<Guid> ids,
        CancellationToken cancellationToken)
    {
        var idList = ids.Distinct().Where(id => id != Guid.Empty).ToArray();
        if (idList.Length == 0)
            return new Dictionary<Guid, string>();

        // 1 query batch (sem N+1). Indexed PK lookup.
        return await _db.Customers
            .Where(c => idList.Contains(c.Id))
            .Select(c => new { c.Id, c.Name })
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);
    }

    public void Add(Customer customer) => _db.Customers.Add(customer);

    public void Update(Customer customer) => _db.Customers.Update(customer);
}
