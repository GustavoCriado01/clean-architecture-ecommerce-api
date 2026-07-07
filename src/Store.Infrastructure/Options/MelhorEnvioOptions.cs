namespace Store.Infrastructure.Options;

/// <summary>
/// Configuração da integração com o Melhor Envio (ADR-054), seção "MelhorEnvio".
///
/// <para>
/// Segredos (<see cref="ClientId"/>, <see cref="ClientSecret"/>) NÃO ficam em
/// appsettings — vêm de variável de ambiente (ex.: <c>MelhorEnvio__ClientSecret</c>),
/// nunca são commitados nem logados. Os tokens OAuth resultantes são cifrados em
/// repouso via <c>ISecretProtector</c> (Data Protection) — ver Fase 2 do plano.
/// </para>
///
/// <para>
/// Conta única da loja na v1 (um vendedor Melhor Envio). <see cref="Sandbox"/>
/// controla o ambiente; em produção, aponte <see cref="BaseUrl"/> para
/// <c>https://www.melhorenvio.com.br</c> e desligue <see cref="Sandbox"/>.
/// </para>
/// </summary>
public sealed class MelhorEnvioOptions
{
    public const string SectionName = "MelhorEnvio";

    /// <summary>URL base do ambiente (sandbox por padrão). Usada para OAuth e API v2.</summary>
    public string BaseUrl { get; set; } = "https://sandbox.melhorenvio.com.br";

    /// <summary>True = ambiente de testes (sandbox); dado de registro/pedido não se comunica com produção.</summary>
    public bool Sandbox { get; set; } = true;

    /// <summary>Client ID do app cadastrado no painel do Melhor Envio (env var).</summary>
    public string ClientId { get; set; } = string.Empty;

    /// <summary>Client Secret do app (env var — nunca em appsettings/log).</summary>
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>
    /// URL de redirecionamento (callback) idêntica à cadastrada no app. Ex.:
    /// <c>http://localhost:8080/api/integrations/melhor-envio/callback</c> em dev.
    /// </summary>
    public string RedirectUri { get; set; } = "http://localhost:8080/api/integrations/melhor-envio/callback";

    /// <summary>Scopes solicitados no fluxo OAuth (separados por espaço).</summary>
    public string Scopes { get; set; } =
        "cart-read cart-write shipping-calculate shipping-generate shipping-checkout shipping-print shipping-cancel shipping-tracking ecommerce-shipping";

    /// <summary>
    /// User-Agent obrigatório do Melhor Envio: nome da aplicação + e-mail de contato.
    /// Sem isso a API bloqueia as requisições.
    /// </summary>
    public string UserAgent { get; set; } = "Store E-commerce (contato@store.local)";

    /// <summary>Timeout das chamadas HTTP ao Melhor Envio (segundos).</summary>
    public int TimeoutSeconds { get; set; } = 15;

    /// <summary>
    /// Opcional: URL do Admin para redirecionar o navegador após o callback (ex.:
    /// <c>http://localhost:5173/integrations/melhor-envio</c>). Vazio → o callback
    /// devolve uma página simples de confirmação.
    /// </summary>
    public string? PostConnectRedirectUrl { get; set; }

    // ---- Origem e pacote (cotação, ADR-054) ----
    // Na v1 usamos um pacote único com dimensões padrão e peso = peso/item × quantidade.
    // Dimensões/peso reais por produto ficam como melhoria futura.

    /// <summary>CEP de origem da loja (remetente). Obrigatório para cotar.</summary>
    public string FromPostalCode { get; set; } = string.Empty;

    /// <summary>Peso padrão por item (kg), multiplicado pela quantidade total.</summary>
    public decimal DefaultItemWeightKg { get; set; } = 0.3m;

    public int PackageHeightCm { get; set; } = 4;
    public int PackageWidthCm { get; set; } = 12;
    public int PackageLengthCm { get; set; } = 17;

    /// <summary>Moeda usada no custo de frete (Melhor Envio opera em BRL).</summary>
    public string Currency { get; set; } = "BRL";

    /// <summary>Dados do remetente (loja) usados ao criar a etiqueta (ADR-054).</summary>
    public MelhorEnvioSenderOptions Sender { get; set; } = new();

    /// <summary>Base URL normalizada (sem barra final) para compor endpoints.</summary>
    public string NormalizedBaseUrl => BaseUrl.TrimEnd('/');
}

/// <summary>Remetente da loja para geração de etiqueta no Melhor Envio.</summary>
public sealed class MelhorEnvioSenderOptions
{
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Email { get; set; }
    /// <summary>CPF ou CNPJ do remetente (só dígitos são enviados).</summary>
    public string? Document { get; set; }
    public string Address { get; set; } = string.Empty;
    public string Number { get; set; } = string.Empty;
    public string? Complement { get; set; }
    public string District { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    /// <summary>UF de 2 letras (ex.: SP).</summary>
    public string StateAbbr { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;
}
