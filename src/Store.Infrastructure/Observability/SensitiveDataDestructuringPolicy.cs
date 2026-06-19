using System.Reflection;
using Serilog.Core;
using Serilog.Events;

namespace Store.Infrastructure.Observability;

/// <summary>
/// Rede de segurança contra vazamento em logs (ADR-049): quando um objeto do domínio é
/// destruturado (<c>@</c>), redige propriedades com nomes sensíveis (senha/token/cartão/
/// secret/etc.). Limitado a tipos <c>Store.*</c> para não interferir na serialização de
/// tipos de framework. A primeira linha de defesa continua sendo logar IDs, não objetos.
/// </summary>
public sealed class SensitiveDataDestructuringPolicy : IDestructuringPolicy
{
    private static readonly string[] SensitiveTokens =
    {
        "password", "passwordhash", "token", "authorization", "secret", "apikey",
        "api_key", "cvv", "cardnumber", "card_number", "pan", "refreshtoken",
        "resettoken", "confirmationcode", "confirmationtoken",
    };

    public bool TryDestructure(object value, ILogEventPropertyValueFactory factory, out LogEventPropertyValue result)
    {
        result = null!;
        if (value is null) return false;

        var type = value.GetType();
        if (type.IsPrimitive || value is string || value is decimal || value is DateTime || value is Guid)
            return false;
        // Só intervém em objetos do próprio sistema (evita mexer em tipos de framework).
        if (type.Namespace is null || !type.Namespace.StartsWith("Store.", StringComparison.Ordinal))
            return false;

        var props = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.GetIndexParameters().Length == 0);

        var logProps = new List<LogEventProperty>();
        foreach (var p in props)
        {
            object? propValue;
            try { propValue = p.GetValue(value); }
            catch { continue; }

            if (IsSensitive(p.Name)) propValue = "***redacted***";
            logProps.Add(new LogEventProperty(p.Name, factory.CreatePropertyValue(propValue, destructureObjects: true)));
        }

        result = new StructureValue(logProps, type.Name);
        return true;
    }

    private static bool IsSensitive(string name)
    {
        foreach (var token in SensitiveTokens)
            if (name.Contains(token, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }
}
