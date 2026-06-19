using Store.Application.Common;

namespace Store.Api.Common;

/// <summary>
/// Traduz o parâmetro de query <c>status</c> das listagens administrativas
/// (ADR-038) em (<see cref="bool"/>? IsActive, <see cref="SoftDeleteScope"/>).
/// Valores: <c>active</c>, <c>inactive</c>, <c>deleted</c>, <c>all</c>.
///
/// Por decisão de UX, a operação padrão NÃO mistura removidos: <c>all</c> retorna
/// ativos + inativos (não removidos); removidos têm a visão dedicada <c>deleted</c>.
/// Entidades sem o conceito de "inativo" (ex.: Cliente) ignoram <c>IsActive</c>.
/// </summary>
public static class AdminListStatusFilter
{
    public static (bool? IsActive, SoftDeleteScope Scope) Parse(string? status) =>
        (status?.Trim().ToLowerInvariant()) switch
        {
            "active" => (true, SoftDeleteScope.NotDeleted),
            "inactive" => (false, SoftDeleteScope.NotDeleted),
            "deleted" => ((bool?)null, SoftDeleteScope.OnlyDeleted),
            // "all" e desconhecido → ativos + inativos, sem removidos.
            _ => ((bool?)null, SoftDeleteScope.NotDeleted),
        };

    /// <summary>Variante para entidades sem "inativo" (só removido/não removido).</summary>
    public static SoftDeleteScope ParseScope(string? status) =>
        (status?.Trim().ToLowerInvariant()) switch
        {
            "deleted" => SoftDeleteScope.OnlyDeleted,
            _ => SoftDeleteScope.NotDeleted,
        };
}
