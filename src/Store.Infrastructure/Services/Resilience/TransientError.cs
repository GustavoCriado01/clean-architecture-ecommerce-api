using System.Net.Sockets;
using Polly.CircuitBreaker;
using Polly.Timeout;
using Store.Application.Common;

namespace Store.Infrastructure.Services.Resilience;

/// <summary>
/// Classifica erros transitórios (passíveis de retry) vs permanentes — ADR-039.
/// Transitórios: timeout, falhas de rede e <see cref="TransientIntegrationException"/>
/// (lançada por providers em 5xx/408/429). Permanentes (400/401/403/404/validação)
/// são retornados como dado e NÃO chegam aqui como exceção.
/// </summary>
internal static class TransientError
{
    public static bool IsTransient(Exception ex) => ex switch
    {
        TransientIntegrationException => true,
        TimeoutRejectedException => true,
        HttpRequestException => true,
        SocketException => true,
        IOException => true,
        // Circuito aberto NÃO é retry-able pela própria pipeline (já está protegendo).
        BrokenCircuitException => false,
        _ => ex.InnerException is HttpRequestException or SocketException or IOException,
    };
}
