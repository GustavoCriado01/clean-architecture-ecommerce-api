namespace Store.Application.Common;

/// <summary>
/// Escopo de delete lógico para consultas administrativas (ADR-038). Não usamos
/// Global Query Filter; o escopo é sempre explícito. As queries públicas/da Store
/// ignoram este enum e SEMPRE excluem deletados.
/// </summary>
public enum SoftDeleteScope
{
    /// <summary>Apenas registros não removidos (operação normal).</summary>
    NotDeleted = 0,

    /// <summary>Apenas registros removidos logicamente.</summary>
    OnlyDeleted = 1,

    /// <summary>Todos os registros, removidos ou não.</summary>
    All = 2
}
