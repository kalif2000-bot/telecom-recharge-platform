namespace Provider.MockApi.Services;

public sealed class ProviderApiKeyMiddleware(RequestDelegate next, IConfiguration configuration)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments("/health") || context.Request.Path.StartsWithSegments("/swagger"))
        {
            await next(context);
            return;
        }

        var expected = configuration["Security:ApiKey"];
        var supplied = context.Request.Headers["X-API-Key"].ToString();
        if (string.IsNullOrWhiteSpace(expected) || !string.Equals(expected, supplied, StringComparison.Ordinal))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { error = "Authentication failed." });
            return;
        }

        await next(context);
    }
}
