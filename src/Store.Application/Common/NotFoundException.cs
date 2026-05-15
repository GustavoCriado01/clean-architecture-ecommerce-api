namespace Store.Application.Common;

public sealed class NotFoundException : Exception
{
    public string EntityName { get; }
    public object Key { get; }

    public NotFoundException(string entityName, object key)
        : base($"{entityName} '{key}' não encontrado.")
    {
        EntityName = entityName;
        Key = key;
    }
}
