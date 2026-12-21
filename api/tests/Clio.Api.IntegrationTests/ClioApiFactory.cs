using Clio.Infrastructure.Autenticacao;
using Clio.Infrastructure.Email;
using Clio.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.PostgreSql;

namespace Clio.Api.IntegrationTests;

/// <summary>
/// Sobe a API contra um Postgres real (container descartável) com as migrações aplicadas.
/// E-mail e Google são substituídos por dublês.
/// </summary>
public sealed class ClioApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string UrlWeb = "http://web.teste";
    public const string UrlImagens = "http://imagens.teste/clio";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public CaixaDeEmailsFake Emails { get; } = new();
    public GoogleFake Google { get; } = new();
    public ArmazenamentoFake Armazenamento { get; } = new();

    /// <summary>Jobs enfileirados (exportação, exclusão), rodados pelo teste.</summary>
    public FilaJobsFake Jobs => Services.GetRequiredService<FilaJobsFake>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Clio", _postgres.GetConnectionString());
        builder.UseSetting("Autenticacao:Jwt:Chave", "chave-de-teste-com-mais-de-32-caracteres!");
        builder.UseSetting("Autenticacao:UrlWeb", UrlWeb);
        builder.UseSetting("Autenticacao:SegundosToleranciaReuso", "0");
        builder.UseSetting("Email:SmtpHost", "smtp.invalido");
        builder.UseSetting("LimiteTentativas:AutenticacaoPorMinuto", "10000");
        builder.UseSetting("Catalogos:OpenLibrary:Ativo", "false"); // testes nunca saem para a internet
        builder.UseSetting("Catalogos:Tmdb:TokenLeitura", "");
        builder.UseSetting("Armazenamento:Endpoint", "http://armazenamento.teste");
        builder.UseSetting("Armazenamento:Bucket", "clio");
        builder.UseSetting("Armazenamento:ChaveAcesso", "teste");
        builder.UseSetting("Armazenamento:ChaveSecreta", "teste");
        builder.UseSetting("Armazenamento:UrlPublica", UrlImagens);
        builder.UseSetting("Jobs:Ativo", "false"); // sem Hangfire: os testes rodam os jobs com Jobs.ExecutarAsync()

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEnviadorEmail>();
            services.AddSingleton<IEnviadorEmail>(Emails);
            services.RemoveAll<IValidadorTokenGoogle>();
            services.AddSingleton<IValidadorTokenGoogle>(Google);
            services.RemoveAll<Clio.Infrastructure.Imagens.IArmazenamento>();
            services.AddSingleton<Clio.Infrastructure.Imagens.IArmazenamento>(Armazenamento);
            services.AddSingleton<FilaJobsFake>();
            services.AddSingleton<Clio.Infrastructure.Jobs.IFilaJobs>(s => s.GetRequiredService<FilaJobsFake>());
        });
    }

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClioDbContext>();
        await db.Database.MigrateAsync();
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}
