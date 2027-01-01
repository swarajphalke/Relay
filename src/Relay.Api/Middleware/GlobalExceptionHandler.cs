using Relay.Application.Common.Exceptions;
using Relay.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Relay.Api.Middleware;

public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;
    private readonly IHostEnvironment _environment;

    public GlobalExceptionHandler(
        ILogger<GlobalExceptionHandler> logger,
        IHostEnvironment environment)
    {
        _logger = logger;
        _environment = environment;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, title, detail, code, errors) = MapException(exception);

        if (statusCode >= 500)
        {
            _logger.LogError(exception, "Unhandled exception on {Method} {Path}",
                httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            _logger.LogWarning("Handled {StatusCode} ({Code}) on {Method} {Path}: {Message}",
                statusCode, code, httpContext.Request.Method, httpContext.Request.Path, exception.Message);
        }

        ProblemDetails problem = errors is not null
            ? new ValidationProblemDetails(errors)
            {
                Status = statusCode,
                Title = title,
                Detail = detail,
                Instance = httpContext.Request.Path,
                Type = $"https://httpstatuses.com/{statusCode}"
            }
            : new ProblemDetails
            {
                Status = statusCode,
                Title = title,
                Detail = detail,
                Instance = httpContext.Request.Path,
                Type = $"https://httpstatuses.com/{statusCode}"
            };

        problem.Extensions["code"] = code;
        problem.Extensions["traceId"] = httpContext.TraceIdentifier;

        httpContext.Response.StatusCode = statusCode;
        httpContext.Response.ContentType = "application/problem+json";
        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
        return true;
    }

    private (int StatusCode, string Title, string Detail, string Code, IDictionary<string, string[]>? Errors) MapException(Exception ex) =>
        ex switch
        {
            ValidationAppException v => (v.StatusCode, "Validation Failed", v.Message, v.Code, v.Errors),
            AppException app => (app.StatusCode, StatusTitle(app.StatusCode), app.Message, app.Code, null),
            DomainException dom => (StatusCodes.Status400BadRequest, "Domain Rule Violation", dom.Message, dom.Code, null),
            DbUpdateConcurrencyException => (
                StatusCodes.Status409Conflict,
                "Concurrency Conflict",
                "This record was modified by another user. Please reload the latest version and retry.",
                "concurrency_conflict",
                null),
            _ => (
                StatusCodes.Status500InternalServerError,
                "Internal Server Error",
                _environment.IsDevelopment() ? ex.Message : "An unexpected error occurred. Please try again later.",
                "internal_error",
                null)
        };

    private static string StatusTitle(int statusCode) => statusCode switch
    {
        400 => "Bad Request",
        401 => "Unauthorized",
        403 => "Forbidden",
        404 => "Not Found",
        409 => "Conflict",
        _ => "Error"
    };
}
