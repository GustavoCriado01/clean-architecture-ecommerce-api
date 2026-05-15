using System.Diagnostics;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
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
            InsufficientStockException is_ => Build(StatusCodes.Status409Conflict, "Estoque insuficiente", is_.Message, httpContext, traceId),
            InvalidOrderStatusTransitionException it => BuildOrderTransition(it, httpContext, traceId),
            InvalidPaymentStatusTransitionException pt => BuildPaymentTransition(pt, httpContext, traceId),
            InvalidCouponException ic => Build(StatusCodes.Status409Conflict, "Cupom inválido", ic.Message, httpContext, traceId),
            DomainException de => Build(StatusCodes.Status400BadRequest, "Regra de domínio violada", de.Message, httpContext, traceId),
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
