namespace Store.Domain.Admin;

/// <summary>
/// Perfis administrativos do painel (RBAC básico). Cada <see cref="AdminUser"/>
/// possui exatamente UMA role — não há muitos-para-muitos nesta fase.
/// A matriz de permissões por perfil vive na camada de Application
/// (mapa role → permissões), mantendo o domínio livre de regras de tela.
/// </summary>
public enum AdminRole
{
    /// <summary>Acesso total ao painel, incluindo gestão de usuários admin.</summary>
    Administrator = 1,

    /// <summary>Atendimento ao cliente: clientes, pedidos, rastreio.</summary>
    Support = 2,

    /// <summary>Financeiro: pagamentos, reembolsos, notas fiscais.</summary>
    Finance = 3,

    /// <summary>Logística: pedidos, estoque, movimentações, envio.</summary>
    Logistics = 4,

    /// <summary>
    /// Auditor: acesso EXCLUSIVO à trilha de auditoria (somente leitura).
    /// Segregação de funções — não executa nenhuma ação operacional.
    /// </summary>
    Auditor = 5
}
