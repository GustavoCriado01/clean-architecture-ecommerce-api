namespace Store.Domain.Customers;

/// <summary>Natureza do cadastro do cliente (para fins fiscais/atendimento).</summary>
public enum CustomerType
{
    /// <summary>Pessoa física.</summary>
    Individual = 1,
    /// <summary>Pessoa jurídica.</summary>
    Company = 2
}
