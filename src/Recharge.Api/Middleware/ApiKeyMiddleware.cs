namespace Recharge.Api.Middleware;

public sealed class ApiKeyMiddleware(RequestDelegate next, IConfiguration configuration, ILogger<ApiKeyMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments("/health") || context.Request.Path.StartsWithSegments("/swagger"))
        {
            await next(context);
            return;
        }

        var expected = configuration["Security:ApiKey"];
        if (string.IsNullOrWhiteSpace(expected) ||
            !context.Request.Headers.TryGetValue("X-API-Key", out var supplied) ||
            !string.Equals(supplied.ToString(), expected, StringComparison.Ordinal))
        {
            logger.LogWarning("Authentication failure for {Method} {Path}", context.Request.Method, context.Request.Path);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { error = "Authentication failed." });
            return;
        }

        await next(context);
    }
}
