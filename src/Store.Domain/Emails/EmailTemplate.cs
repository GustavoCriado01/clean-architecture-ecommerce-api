using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Emails;

/// <summary>
/// Template de e-mail persistido. <see cref="Key"/> é o identificador único
/// usado pelos handlers para resolver o template (ex: "customer.order.created").
/// <see cref="HtmlBody"/> e <see cref="TextBody"/> aceitam placeholders no
/// formato <c>{nome}</c>, substituídos pelo renderer em runtime.
/// </summary>
public sealed class EmailTemplate : Entity
{
    public string Key { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string Subject { get; private set; } = null!;
    public string HtmlBody { get; private set; } = null!;
    public string TextBody { get; private set; } = null!;
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private EmailTemplate() { }

    public EmailTemplate(
        string key,
        string name,
        string subject,
        string htmlBody,
        string textBody,
        DateTime now,
        bool isActive = true)
    {
        if (string.IsNullOrWhiteSpace(key)) throw new DomainException("Key é obrigatória.");
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("Nome é obrigatório.");
        if (string.IsNullOrWhiteSpace(subject)) throw new DomainException("Subject é obrigatório.");
        if (string.IsNullOrWhiteSpace(htmlBody) && string.IsNullOrWhiteSpace(textBody))
            throw new DomainException("Informe ao menos um corpo (HTML ou texto).");

        Key = key.Trim();
        Name = name.Trim();
        Subject = subject.Trim();
        HtmlBody = htmlBody ?? string.Empty;
        TextBody = textBody ?? string.Empty;
        IsActive = isActive;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public void Update(string subject, string htmlBody, string textBody, DateTime now)
    {
        Subject = subject;
        HtmlBody = htmlBody;
        TextBody = textBody;
        UpdatedAt = now;
    }
}
