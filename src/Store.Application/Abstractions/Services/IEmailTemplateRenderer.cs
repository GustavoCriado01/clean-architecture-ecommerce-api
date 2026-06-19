namespace Store.Application.Abstractions.Services;

public interface IEmailTemplateRenderer
{
    /// <summary>Substitui placeholders no formato <c>{nome}</c>.</summary>
    string Render(string template, IDictionary<string, string> model);
}
