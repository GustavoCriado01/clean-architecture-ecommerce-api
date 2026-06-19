using System.Text.RegularExpressions;
using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Categories;

public sealed class Category : AggregateRoot, ISoftDeletable
{
    private static readonly Regex SlugPattern = new(
        @"^[a-z0-9]+(-[a-z0-9]+)*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public string Name { get; private set; } = null!;
    public string Slug { get; private set; } = null!;
    public bool IsActive { get; private set; }

    // Delete lógico (ADR-038). Categoria removida some da Store; não aceita novos
    // produtos; é preservada para snapshots/histórico.
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    public Guid? DeletedByAdminUserId { get; private set; }
    public string? DeleteReason { get; private set; }

    private Category() { }

    public Category(string name, string slug)
    {
        SetName(name);
        SetSlug(slug);
        IsActive = true;
    }

    public void Rename(string name) => SetName(name);
    public void ChangeSlug(string slug) => SetSlug(slug);

    public void Activate()
    {
        if (IsDeleted) throw new DomainException("Categoria removida não pode ser ativada. Restaure-a primeiro.");
        IsActive = true;
    }

    public void Deactivate() => IsActive = false;

    /// <summary>
    /// Delete lógico (ADR-038). A regra de "categoria sem produtos ativos" é
    /// validada na camada de aplicação (precisa consultar produtos) antes daqui.
    /// </summary>
    public void SoftDelete(Guid adminUserId, string? reason, DateTime now)
    {
        if (adminUserId == Guid.Empty) throw new DomainException("Administrador é obrigatório para remover.");
        if (IsDeleted) throw new DomainException("Categoria já está removida.");

        IsDeleted = true;
        DeletedAt = now;
        DeletedByAdminUserId = adminUserId;
        DeleteReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    public void Restore(Guid adminUserId, DateTime now)
    {
        if (adminUserId == Guid.Empty) throw new DomainException("Administrador é obrigatório para restaurar.");
        if (!IsDeleted) throw new DomainException("Categoria não está removida.");

        IsDeleted = false;
        DeletedAt = null;
        DeletedByAdminUserId = null;
        DeleteReason = null;
    }

    private void SetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Nome é obrigatório.");
        var trimmed = name.Trim();
        if (trimmed.Length is < 2 or > 100)
            throw new DomainException("Nome deve ter entre 2 e 100 caracteres.");
        Name = trimmed;
    }

    private void SetSlug(string slug)
    {
        if (string.IsNullOrWhiteSpace(slug))
            throw new DomainException("Slug é obrigatório.");
        var normalized = slug.Trim().ToLowerInvariant();
        if (normalized.Length is < 2 or > 100)
            throw new DomainException("Slug deve ter entre 2 e 100 caracteres.");
        if (!SlugPattern.IsMatch(normalized))
            throw new DomainException("Slug contém caracteres inválidos.");
        Slug = normalized;
    }
}
