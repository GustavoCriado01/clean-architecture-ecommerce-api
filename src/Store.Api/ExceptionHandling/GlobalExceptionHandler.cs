using System.Diagnostics;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Store.Application.Common;
using Store.Domain.Exceptions;

namespace Store.Api.ExceptionHandling;

internal sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly IHostEnvironment _env;
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(IHostEnvironment env, ILogger<GlobalExceptionHandler> logger)
    {
        _env = env;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var traceId = Activity.Current?.Id ?? httpContext.TraceIdentifier;
        ProblemDetails problem = exception switch
        {
            ValidationException ve => BuildValidationProblem(ve, httpContext, traceId),
            NotFoundException nf => Build(StatusCodes.Status404NotFound, "Recurso não encontrado", nf.Message, httpContext, traceId),
            UnauthorizedAccessException ua => Build(StatusCodes.Status403Forbidden, "Acesso negado", ua.Message, httpContext, traceId),
            EmailNotConfirmedException enc => BuildEmailNotConfirmed(enc, httpContext, traceId),
            PurchaseBlockedException pb => BuildPurchaseBlocked(pb, httpContext, traceId),
            EmailConfirmationCooldownException cd => BuildCooldown(cd, httpContext, traceId),
            BusinessRuleException br => BuildBusinessRule(br, httpContext, traceId),
            // Kill switch intencional (ADR-046) — não é erro técnico.
            FeatureDisabledException fd => BuildFeatureDisabled(fd, httpContext, traceId),
            // Exportação acima do limite (ADR-047) — refine os filtros.
            ExportLimitExceededException ele => BuildCoded(StatusCodes.Status409Conflict, "Exportação muito grande", ele.Message, "export_limit_exceeded", httpContext, traceId),
            ExportDisabledException ede => BuildCoded(StatusCodes.Status409Conflict, "Exportação indisponível", ede.Message, "export_disabled", httpContext, traceId),
            InsufficientStockException is_ => Build(StatusCodes.Status409Conflict, "Estoque insuficiente", is_.Message, httpContext, traceId),
            InvalidOrderStatusTransitionException it => BuildOrderTransition(it, httpContext, traceId),
            InvalidPaymentStatusTransitionException pt => BuildPaymentTransition(pt, httpContext, traceId),
            InvalidCouponException ic => Build(StatusCodes.Status409Conflict, "Cupom inválido", ic.Message, httpContext, traceId),
            // Idempotência (ADR-040): mesma key com payload diferente / operação em andamento.
            IdempotencyConflictException idc => BuildIdempotency(StatusCodes.Status409Conflict, "Conflito de idempotência", idc.Message, "idempotency_conflict", httpContext, traceId),
            IdempotencyInProgressException iip => BuildIdempotency(StatusCodes.Status409Conflict, "Operação em andamento", iip.Message, "idempotency_in_progress", httpContext, traceId),
            DomainException de => Build(StatusCodes.Status400BadRequest, "Regra de domínio violada", de.Message, httpContext, traceId),
            // Concorrência otimista (ADR-044): xmin do Product detectou alteração paralela.
            DbUpdateConcurrencyException => BuildConcurrency(httpContext, traceId),
            DbUpdateException dbu when IsUniqueViolation(dbu) => Build(StatusCodes.Status409Conflict, "Conflito de concorrência", "A operação conflitou com outra em andamento. Tente novamente.", httpContext, traceId),
            _ => BuildUnexpected(exception, httpContext, traceId),
        };

        if (problem.Status >= 500)
            _logger.LogError(exception, "Erro inesperado em {Path}", httpContext.Request.Path);
        else
            _logger.LogInformation(exception, "Falha tratada em {Path} ({Status})", httpContext.Request.Path, problem.Status);

        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        await httpContext.Response.WriteAsJsonAsync(problem, problem.GetType(), options: null, contentType: "application/problem+json", cancellationToken);
        return true;
    }

    private static ValidationProblemDetails BuildValidationProblem(
        ValidationException ex,
        HttpContext httpContext,
        string traceId)
    {
        var errors = ex.Errors
            .GroupBy(e => e.PropertyName)
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());

        var details = new ValidationProblemDetails(errors)
        {
            Type = "https://datatracker.ietf.org/doc/html/rfc7231#section-6.5.1",
            Title = "Erro de validação",
            Status = StatusCodes.Status400BadRequest,
            Instance = httpContext.Request.Path,
        };
        details.Extensions["traceId"] = traceId;
        AddCorrelationId(details, httpContext);
        return details;
    }

    private static ProblemDetails Build(int status, string title, string detail, HttpContext httpContext, string traceId)
    {
        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path,
        };
        problem.Extensions["traceId"] = traceId;
        AddCorrelationId(problem, httpContext);
        return problem;
    }

    // ADR-049: expõe o correlationId como "código de suporte" no ProblemDetails para que
    // cliente/admin possam informá-lo e a operação encontrar tudo nos logs (JSONL).
    private static void AddCorrelationId(ProblemDetails problem, HttpContext httpContext)
    {
        if (httpContext.Items.TryGetValue(Middleware.CorrelationIdMiddleware.ItemsKey, out var value)
            && value is string correlationId && !string.IsNullOrWhiteSpace(correlationId))
        {
            problem.Extensions["correlationId"] = correlationId;
        }
    }

    private static ProblemDetails BuildIdempotency(
        int status, string title, string detail, string code, HttpContext httpContext, string traceId)
    {
        var problem = Build(status, title, detail, httpContext, traceId);
        problem.Extensions["code"] = code;
        return problem;
    }

    // ADR-044 — propaga o `code` estável da regra de negócio para o frontend reagir
    // a casos específicos (ex.: confirmação reforçada) sem depender do texto.
    private static ProblemDetails BuildBusinessRule(
        BusinessRuleException ex, HttpContext httpContext, string traceId)
    {
        var problem = Build(StatusCodes.Status409Conflict, "Regra de negócio violada", ex.Message, httpContext, traceId);
        if (!string.IsNullOrWhiteSpace(ex.Code))
            problem.Extensions["code"] = ex.Code;
        return problem;
    }

    private static ProblemDetails BuildFeatureDisabled(
        FeatureDisabledException ex, HttpContext httpContext, string traceId)
    {
        var problem = Build(StatusCodes.Status409Conflict, "Operação indisponível", ex.Message, httpContext, traceId);
        problem.Extensions["code"] = "feature_disabled";
        problem.Extensions["flag"] = ex.FlagKey;
        return problem;
    }

    private static ProblemDetails BuildCoded(
        int status, string title, string detail, string code, HttpContext httpContext, string traceId)
    {
        var problem = Build(status, title, detail, httpContext, traceId);
        problem.Extensions["code"] = code;
        return problem;
    }

    private static ProblemDetails BuildConcurrency(HttpContext httpContext, string traceId)
    {
        var problem = Build(
            StatusCodes.Status409Conflict,
            "Conflito de concorrência",
            "O estoque deste produto foi alterado por outra operação. Atualize a página e tente novamente.",
            httpContext,
            traceId);
        problem.Extensions["code"] = "concurrency_conflict";
        return problem;
    }

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    private static ProblemDetails BuildEmailNotConfirmed(
        EmailNotConfirmedException ex,
        HttpContext httpContext,
        string traceId)
    {
        var problem = Build(StatusCodes.Status403Forbidden, "E-mail não confirmado", ex.Message, httpContext, traceId);
        problem.Extensions["code"] = "email_not_confirmed";
        return problem;
    }

    private static ProblemDetails BuildPurchaseBlocked(
        PurchaseBlockedException ex,
        HttpContext httpContext,
        string traceId)
    {
        var problem = Build(StatusCodes.Status403Forbidden, "Compra bloqueada", ex.Message, httpContext, traceId);
        problem.Extensions["code"] = "purchase_blocked";
        return problem;
    }

    private static ProblemDetails BuildCooldown(
        EmailConfirmationCooldownException ex,
        HttpContext httpContext,
        string traceId)
    {
        var problem = Build(StatusCodes.Status429TooManyRequests, "Aguarde para reenviar", ex.Message, httpContext, traceId);
        problem.Extensions["code"] = "resend_cooldown";
        problem.Extensions["retryAfterSeconds"] = ex.RetryAfterSeconds;
        httpContext.Response.Headers.RetryAfter = ex.RetryAfterSeconds.ToString();
        return problem;
    }

    private static ProblemDetails BuildOrderTransition(
        InvalidOrderStatusTransitionException ex,
        HttpContext httpContext,
        string traceId)
    {
        var problem = Build(StatusCodes.Status409Conflict, "Transição de status de pedido inválida", ex.Message, httpContext, traceId);
        problem.Extensions["from"] = ex.From.ToString();
        problem.Extensions["to"] = ex.To.ToString();
        return problem;
    }

    private static ProblemDetails BuildPaymentTransition(
        InvalidPaymentStatusTransitionException ex,
        HttpContext httpContext,
        string traceId)
    {
        var problem = Build(StatusCodes.Status409Conflict, "Transição de status de pagamento inválida", ex.Message, httpContext, traceId);
        problem.Extensions["from"] = ex.From.ToString();
        problem.Extensions["to"] = ex.To.ToString();
        return problem;
    }

    private ProblemDetails BuildUnexpected(Exception ex, HttpContext httpContext, string traceId)
    {
        var problem = Build(
            StatusCodes.Status500InternalServerError,
            "Erro inesperado",
            "Ocorreu uma falha inesperada ao processar a requisição.",
            httpContext,
            traceId);

        if (_env.IsDevelopment())
            problem.Extensions["exception"] = ex.ToString();

        return problem;
    }
}
