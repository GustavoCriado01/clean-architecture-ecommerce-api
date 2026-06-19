using Microsoft.Extensions.Logging;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Domain.Admin;

namespace Store.Application.Auditing;

/// <summary>
/// Persiste eventos de acesso administrativo (login/negação) imediatamente, em
/// gravação própria. Resiliente: nunca propaga exceção para o fluxo de login.
/// O e-mail é mascarado antes de persistir (anti-vazamento).
/// </summary>
internal sealed class AdminAccessLogger : IAdminAccessLogger
{
    private readonly IAdminAccessLogRepository _repository;
    private readonly IAdminAccessContext _context;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<AdminAccessLogger> _logger;

    public AdminAccessLogger(
        IAdminAccessLogRepository repository,
        IAdminAccessContext context,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        ILogger<AdminAccessLogger> logger)
    {
        _repository = repository;
        _context = context;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _logger = logger;
    }

    public async Task LogAsync(
        AdminAccessEvent @event,
        string? emailAttempted = null,
        Guid? adminUserId = null,
        string? reasonCode = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var log = new AdminAccessLog(
                @event,
                _clock.UtcNow,
                adminUserId,
                MaskEmail(emailAttempted),
                _context.IpAddress,
                _context.UserAgent,
                reasonCode,
                _context.Path,
                _context.CorrelationId);

            _repository.Add(log);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            // Logar nunca pode derrubar o login. Falha vira log técnico.
            _logger.LogError(ex, "Falha ao registrar AdminAccessLog ({Event}).", @event);
        }
    }

    /// <summary>
    /// Mascara o e-mail preservando só a 1ª letra do local-part e o domínio:
    /// <c>ana@loja.com</c> → <c>a***@loja.com</c>. Sem <c>@</c>, mascara o miolo.
    /// </summary>
    internal static string? MaskEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return null;
        var value = email.Trim();
        var at = value.IndexOf('@');
        if (at <= 0)
            return value.Length <= 1 ? "*" : value[0] + new string('*', Math.Min(3, value.Length - 1));

        var local = value[..at];
        var domain = value[at..];
        var head = local[0];
        return head + "***" + domain;
    }
}
