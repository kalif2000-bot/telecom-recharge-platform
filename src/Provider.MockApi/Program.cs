using Provider.MockApi.Models;
using Provider.MockApi.Services;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o => o.AddSecurityDefinition("ApiKey", new OpenApiSecurityScheme
{
    Name = "X-API-Key", Type = SecuritySchemeType.ApiKey, In = ParameterLocation.Header
}));
builder.Services.AddSingleton<ProviderSimulator>();

var app = builder.Build();
app.UseMiddleware<ProviderApiKeyMiddleware>();
if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "UP", service = "Provider.MockApi", utc = DateTime.UtcNow }));
app.Run();
