using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Clio.Api.Endpoints;
using Clio.Application;
using Clio.Infrastructure;
using Clio.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);

// Segredos de produção (docs/10 §8) em arquivos, um por chave, como os secrets do Docker:
// /run/secrets/Autenticacao__Jwt__Chave vira Autenticacao:Jwt:Chave. Nada de segredo no repositório
// nem em variáveis de ambiente visíveis no painel do host. Em dev a pasta não existe e nada muda.
builder.Configuration.AddKeyPerFile(builder.Configuration["Segredos:Pasta"] ?? "/run/secrets", optional: true);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// Enums viajam como texto em snake_case ("escuro", "em_andamento"), os mesmos códigos dos docs.
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower)));

builder.Services.AddProblemDetails();
builder.Services.AddOpenApi("v1");
// /health/vivo: o processo responde (sem tocar no banco). /health (e /health/pronto): o banco também.
builder.Services.AddHealthChecks().AddDbContextCheck<ClioDbContext>("postgres", tags: ["pronto"]);

// Observabilidade (docs/10 §8): traces e métricas OpenTelemetry de HTTP, chamadas externas e banco.
// Só saem do processo se OTEL_EXPORTER_OTLP_ENDPOINT estiver configurado (Grafana Cloud, Honeycomb,
// um coletor próprio...); os logs vão sempre para o console, em JSON fora do dev.
var otel = builder.Services.AddOpenTelemetry()
    .ConfigureResource(r => r.AddService("clio-api", serviceVersion: typeof(Program).Assembly.GetName().Version?.ToString()))
    .WithTracing(t => t
        .AddAspNetCoreInstrumentation(o => o.Filter = http => !http.Request.Path.StartsWithSegments("/health"))
        .AddHttpClientInstrumentation()
        .AddNpgsql())
    .WithMetrics(m => m
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddRuntimeInstrumentation()
        .AddMeter("Npgsql"))
    .WithLogging();
if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
{
    otel.UseOtlpExporter();
}

// O web (Next.js) chama a API pelo servidor e repassa o IP do visitante em X-Forwarded-For (o
// limite de tentativas usa esse IP). Só vale o cabeçalho vindo de quem é confiável: loopback e as
// redes em Proxy:RedesConfiaveis (ex.: a rede interna do Docker, onde o web roda). De resto, o IP
// é o da conexão.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.ForwardLimit = builder.Configuration.GetValue("Proxy:LimiteSaltos", 1);
    foreach (var rede in builder.Configuration.GetSection("Proxy:RedesConfiaveis").Get<string[]>() ?? [])
    {
        o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(rede));
    }
});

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

// `Clio.Api --migrar`: aplica as migrações e sai. É o passo de release do deploy, antes de a nova
// versão receber tráfego; a API nunca migra o banco sozinha ao iniciar.
if (args.Contains("--migrar"))
{
    await using var escopo = app.Services.CreateAsyncScope();
    await escopo.ServiceProvider.GetRequiredService<ClioDbContext>().Database.MigrateAsync();
    return;
}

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

app.MapHealthChecks("/health/vivo", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/pronto", new HealthCheckOptions { Predicate = c => c.Tags.Contains("pronto") });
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
