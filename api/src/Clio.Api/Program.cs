using Clio.Api.Endpoints;
using Clio.Application;
using Clio.Infrastructure;
using Clio.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddProblemDetails();
builder.Services.AddOpenApi("v1");
builder.Services.AddHealthChecks().AddDbContextCheck<ClioDbContext>("postgres");

const string CorsWeb = "web";
builder.Services.AddCors(options => options.AddPolicy(CorsWeb, policy => policy
    .WithOrigins(builder.Configuration.GetSection("Cors:Origens").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi(); // /openapi/v1.json: fonte do cliente tipado do web
}

app.UseCors(CorsWeb);

app.MapHealthChecks("/health");

var v1 = app.MapGroup("/v1");
v1.MapStatusEndpoints();

await app.RunAsync();

/// <summary>Exposto para os testes de integração (WebApplicationFactory).</summary>
public partial class Program;
