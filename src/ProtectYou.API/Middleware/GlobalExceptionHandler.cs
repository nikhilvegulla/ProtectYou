using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using ProtectYou.Infrastructure.Data;

namespace ProtectYou.API.Middleware;

/// <summary>
/// The last line of error handling: turns any exception a controller or service did not handle into an
/// RFC 7807 <see cref="ProblemDetails"/> response with a stable <c>code</c> and the request's <c>traceId</c>.
/// Expected business outcomes (validation, not found, conflicts) never reach here: services return them as
/// <c>ServiceResult</c> and the controller maps them to 400/404/409.
/// </summary>
/// <remarks>
/// By the time an exception arrives here, any open transaction has already been rolled back by the unit of
/// work, so nothing was partially saved. Exception messages and stack traces are logged, never returned.
/// </remarks>
public sealed class GlobalExceptionHandler : IExceptionHandler
{
    /// <summary>Non-standard status used when the client disconnected (nginx convention); nobody reads the response.</summary>
    public const int ClientClosedRequest = 499;

    private const string ErrorCodeExtension = "code";

    private readonly IProblemDetailsService _problemDetailsService;
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(IProblemDetailsService problemDetailsService, ILogger<GlobalExceptionHandler> logger)
    {
        _problemDetailsService = problemDetailsService;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            _logger.LogInformation("Request {Method} {Path} was cancelled by the client.", httpContext.Request.Method, httpContext.Request.Path);
            httpContext.Response.StatusCode = ClientClosedRequest;
            return true;
        }

        ErrorResponse response = Describe(DatabaseError.Classify(exception));

        _logger.Log(
            response.Status >= StatusCodes.Status500InternalServerError && response.Status != StatusCodes.Status503ServiceUnavailable
                ? LogLevel.Error
                : LogLevel.Warning,
            exception,
            "Request {Method} {Path} failed with {StatusCode} {ErrorCode}.",
            httpContext.Request.Method,
            httpContext.Request.Path,
            response.Status,
            response.Code);

        httpContext.Response.StatusCode = response.Status;

        if (response.RetryAfterSeconds is { } seconds)
        {
            httpContext.Response.Headers.RetryAfter = seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        var problem = new ProblemDetails
        {
            Status = response.Status,
            Title = response.Title,
            Detail = response.Detail
        };
        problem.Extensions[ErrorCodeExtension] = response.Code;

        return await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problem
        });
    }

    private static ErrorResponse Describe(DatabaseErrorKind kind) => kind switch
    {
        DatabaseErrorKind.Transient => new ErrorResponse(
            StatusCodes.Status503ServiceUnavailable,
            ErrorCodes.TransientDatabaseError,
            "The database was busy and the request was not completed.",
            "Nothing was saved. The request can be retried; retry a payment with the same Idempotency-Key.",
            RetryAfterSeconds: 1),

        DatabaseErrorKind.Unavailable => new ErrorResponse(
            StatusCodes.Status503ServiceUnavailable,
            ErrorCodes.DatabaseUnavailable,
            "The database is unavailable.",
            "The service could not reach its database. Nothing was saved; try again later.",
            RetryAfterSeconds: 30),

        DatabaseErrorKind.UniqueKeyViolation => new ErrorResponse(
            StatusCodes.Status409Conflict,
            ErrorCodes.DuplicateRecord,
            "The change conflicts with a record saved at the same time.",
            "Another request created the same record first. Nothing was saved; reload and check before retrying."),

        _ => new ErrorResponse(
            StatusCodes.Status500InternalServerError,
            ErrorCodes.UnexpectedError,
            "An unexpected error occurred.",
            "Nothing was saved. Quote the traceId when reporting the problem.")
    };

    /// <summary>Error codes for failures that are not business outcomes.</summary>
    public static class ErrorCodes
    {
        public const string TransientDatabaseError = "TransientDatabaseError";
        public const string DatabaseUnavailable = "DatabaseUnavailable";
        public const string DuplicateRecord = "DuplicateRecord";
        public const string UnexpectedError = "UnexpectedError";
    }

    private sealed record ErrorResponse(int Status, string Code, string Title, string Detail, int? RetryAfterSeconds = null);
}
