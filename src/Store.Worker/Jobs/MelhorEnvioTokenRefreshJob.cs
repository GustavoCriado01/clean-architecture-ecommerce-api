using Hangfire;
using Store.Application.Abstractions.Services;

namespace Store.Worker.Jobs;

/// <summary>
/// Mantém o token OAuth do Melhor Envio válido de forma proativa (ADR-054), evitando
/// que o refresh token (45 dias) expire em períodos ociosos. Rede de segurança do
/// refresh-ahead on-demand feito na cotação/envio.
/// </summary>
public sealed class MelhorEnvioTokenRefreshJob
{
    private readonly IMelhorEnvioAuthService _auth;

    public MelhorEnvioTokenRefreshJob(IMelhorEnvioAuthService auth)
    {
        _auth = auth;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 120)]
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await _auth.EnsureValidAsync(cancellationToken);
    }
}
