using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Newsletter;

/// <summary>
/// Inscrição na newsletter da loja. E-mail único (case-insensitive). Guarda o
/// código do cupom de boas-vindas emitido na inscrição, para reexibir em
/// reinscrições sem gerar cupons duplicados.
/// </summary>
public sealed class NewsletterSubscriber : Entity
{
    public string Email { get; private set; } = null!;
    public string? Source { get; private set; }
    public string? WelcomeCouponCode { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private NewsletterSubscriber() { }

    public NewsletterSubscriber(string email, string? source, string? welcomeCouponCode, DateTime now)
    {
        var clean = email?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(clean) || !clean.Contains('@'))
            throw new DomainException("E-mail inválido.");
        Email = clean;
        Source = string.IsNullOrWhiteSpace(source) ? null : source.Trim();
        WelcomeCouponCode = string.IsNullOrWhiteSpace(welcomeCouponCode) ? null : welcomeCouponCode.Trim().ToUpperInvariant();
        CreatedAt = now;
    }
}
