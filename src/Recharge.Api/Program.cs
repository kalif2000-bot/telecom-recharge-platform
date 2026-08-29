using Microsoft.OpenApi.Models;
using Recharge.Api.Data;
using Recharge.Api.Middleware;
using Recharge.Api.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options => options.AddSecurityDefinition("ApiKey", new OpenApiSecurityScheme
{
    Name = "X-API-Key", Type = SecuritySchemeType.ApiKey, In = ParameterLocation.Header, Description = "POS API key"
}));
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddSingleton<SqlConnectionFactory>();
builder.Services.AddScoped<RechargeRepository>();
builder.Services.AddScoped<RechargeService>();
builder.Services.AddScoped<CardService>();
builder.Services.AddHttpClient<ProviderClient>((serviceProvider, client) =>
{
    var config = serviceProvider.GetRequiredService<IConfiguration>();
    client.BaseAddress = new Uri(config["Provider:BaseUrl"] ?? "http://localhost:5101/");
    client.Timeout = TimeSpan.FromSeconds(config.GetValue("Provider:TimeoutSeconds", 5));
    var apiKey = config["Provider:ApiKey"];
    if (!string.IsNullOrWhiteSpace(apiKey)) client.DefaultRequestHeaders.Add("X-API-Key", apiKey);
});
builder.Services.AddHostedService<ReconciliationWorker>();

var app = builder.Build();
app.UseExceptionHandler();
app.UseMiddleware<ApiKeyMiddleware>();
if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "UP", service = "Recharge.Api", utc = DateTime.UtcNow }));
app.Run();
