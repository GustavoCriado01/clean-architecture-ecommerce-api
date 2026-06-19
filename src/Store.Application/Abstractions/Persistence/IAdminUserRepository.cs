using Store.Domain.Admin;

namespace Store.Application.Abstractions.Persistence;

public interface IAdminUserRepository
{
    Task<AdminUser?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<AdminUser?> GetByEmailAsync(string email, CancellationToken cancellationToken);
    Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken);

    /// <summary>Lista todos os usuários admin (poucos registros), ordenados por nome.</summary>
    Task<IReadOnlyList<AdminUser>> ListAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Conta Administradores ATIVOS — base da regra "o sistema nunca pode ficar
    /// sem nenhum Administrator ativo". Use dentro da mesma transação da operação.
    /// </summary>
    Task<int> CountActiveAdministratorsAsync(CancellationToken cancellationToken);

    void Add(AdminUser adminUser);
    void Update(AdminUser adminUser);
}
