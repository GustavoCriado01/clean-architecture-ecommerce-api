using System.Text.RegularExpressions;
using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Categories;

public sealed class Category : AggregateRoot
{
    private static readonly Regex SlugPattern = new(
        @"^[a-z0-9]+(-[a-z0-9]+)*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public string Name { get; private set; } = null!;
    public string Slug { get; private set; } = null!;
    public bool IsActive { get; private set; }

    private Category() { }

    public Category(string name, string slug)
    {
        SetName(name);
        SetSlug(slug);
        IsActive = true;
    }

    public void Rename(string name) => SetName(name);
    public void ChangeSlug(string slug) => SetSlug(slug);
    public void Activate() => IsActive = true;
    public void Deactivate() => IsActive = false;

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
