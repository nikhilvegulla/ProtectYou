using ProtectYou.API.Middleware;

namespace ProtectYou.API.Extensions;

public static class ErrorHandlingExtensions
{
    /// <summary>
    /// Registers RFC 7807 problem details for every error response (each with the request's <c>traceId</c>)
    /// and <see cref="GlobalExceptionHandler"/> for unhandled exceptions.
    /// </summary>
    public static IServiceCollection AddApiErrorHandling(this IServiceCollection services)
    {
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
            context.ProblemDetails.Extensions.TryAdd("traceId", context.HttpContext.TraceIdentifier));
        services.AddExceptionHandler<GlobalExceptionHandler>();
        return services;
    }

    /// <summary>
    /// Adds the exception handler (first, so it covers the whole pipeline) and problem-details bodies for
    /// empty error responses such as an unknown route (404) or a wrong HTTP method (405).
    /// </summary>
    public static WebApplication UseApiErrorHandling(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        return app;
    }
}
