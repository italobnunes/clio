using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Clio.Api.Endpoints;
using Clio.Application;
using Clio.Infrastructure;
using Clio.Infrastructure.Persistence;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// Enums viajam como texto em snake_case ("escuro", "em_andamento"), os mesmos códigos dos docs.
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower)));

builder.Services.AddProblemDetails();
builder.Services.AddOpenApi("v1");
builder.Services.AddHealthChecks().AddDbContextCheck<ClioDbContext>("postgres");

// O web (Next.js) chama a API pelo servidor e repassa o IP do visitante em X-Forwarded-For.
// Por padrão só proxies em loopback são confiáveis; em produção, configurar KnownNetworks.
builder.Services.Configure<ForwardedHeadersOptions>(o => o.ForwardedHeaders = ForwardedHeaders.XForwardedFor);

// Limite de tentativas nos fluxos de conta, por IP (o bloqueio por conta fica com o Identity).
var tentativasPorMinuto = builder.Configuration.GetValue("LimiteTentativas:AutenticacaoPorMinuto", 20);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(AutenticacaoEndpoints.PoliticaLimite, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = tentativasPorMinuto, Window = TimeSpan.FromMinutes(1) }));
});

const string CorsWeb = "web";
builder.Services.AddCors(options => options.AddPolicy(CorsWeb, policy => policy
    .WithOrigins(builder.Configuration.GetSection("Cors:Origens").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

var app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi(); // /openapi/v1.json: fonte do cliente tipado do web
}

app.UseCors(CorsWeb);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");

var v1 = app.MapGroup("/v1");
v1.MapStatusEndpoints();
v1.MapAutenticacaoEndpoints();
v1.MapContaEndpoints();
v1.MapMinhaContaEndpoints();
v1.MapObrasEndpoints();
v1.MapBuscaEndpoints();
v1.MapMuseionEndpoints();
v1.MapRegistrosEndpoints();
v1.MapBibliotecaEndpoints();
v1.MapAnotacoesEndpoints();
v1.MapImagensEndpoints();
v1.MapTempoEndpoints();

await app.RunAsync();

/// <summary>Exposto para os testes de integração (WebApplicationFactory).</summary>
public partial class Program;
