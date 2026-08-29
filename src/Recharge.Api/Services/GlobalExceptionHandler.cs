using Microsoft.AspNetCore.Diagnostics;

namespace Recharge.Api.Services;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        logger.LogError(exception, "Unhandled exception. TraceId={TraceId}", httpContext.TraceIdentifier);
        httpContext.Response.StatusCode = exception switch
        {
            DuplicateCardImportException => StatusCodes.Status409Conflict,
            InvalidDataException => StatusCodes.Status400BadRequest,
            _ => StatusCodes.Status500InternalServerError
        };

        await httpContext.Response.WriteAsJsonAsync(new
        {
            error = exception is InvalidDataException || exception is DuplicateCardImportException ? exception.Message : "An unexpected error occurred.",
            traceId = httpContext.TraceIdentifier
        }, cancellationToken);
        return true;
    }
}
