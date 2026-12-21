using Clio.Infrastructure.Autenticacao;
using Hangfire;
using Hangfire.PostgreSql;
using Clio.Infrastructure.Email;
using Clio.Infrastructure.Identity;
using Clio.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Clio.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Clio")
            ?? throw new InvalidOperationException("Connection string 'Clio' não configurada.");

        services.AddSingleton(TimeProvider.System);

        services.AddDbContext<ClioDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations"))
            .UseSnakeCaseNamingConvention());

        services.AddAutenticacao();
        services.AddEmail();
        services.AddImagens();
        services.AddCatalogos(configuration);
        services.AddJobs(configuration, connectionString);
        return services;
    }

    /// <summary>
    /// Hangfire com armazenamento no próprio Postgres (esquema "hangfire", T2). Com Jobs:Ativo
    /// desligado (testes), nada do Hangfire é registrado e quem registra IFilaJobs é o teste.
    /// </summary>
    private static void AddJobs(this IServiceCollection services, IConfiguration configuration, string connectionString)
    {
        services.AddOptions<Jobs.OpcoesJobs>().BindConfiguration(Jobs.OpcoesJobs.Secao);
        if (!configuration.GetValue($"{Jobs.OpcoesJobs.Secao}:Ativo", true))
        {
            return;
        }

        services.AddHangfire(c => c
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(o => o.UseNpgsqlConnection(connectionString), new PostgreSqlStorageOptions { SchemaName = "hangfire" }));
        services.AddHangfireServer(o => o.WorkerCount = 2);
        services.AddScoped<Jobs.IFilaJobs, Jobs.FilaHangfire>();
        services.AddHostedService<Jobs.AgendaJobsRecorrentes>();
    }

    private static void AddAutenticacao(this IServiceCollection services)
    {
        services.AddOptions<OpcoesAutenticacao>()
            .BindConfiguration(OpcoesAutenticacao.Secao)
            .ValidateDataAnnotations()
            .Validate(o => o.Jwt.Chave.Length >= 32, "Autenticacao:Jwt:Chave precisa ter pelo menos 32 caracteres.")
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<OpcoesAutenticacao>, ValidacaoChaveJwt>();

        // Necessário para os tokens do Identity (confirmação de e-mail, link mágico, redefinição de senha).
        // Em produção, as chaves precisam ser persistidas (ver docs/10 §8).
        services.AddDataProtection();

        services
            .AddIdentityCore<Usuario>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.User.AllowedUserNameCharacters = ""; // UserName = e-mail; qualquer caractere válido
                options.SignIn.RequireConfirmedEmail = true;

                // Comprimento acima de complexidade (recomendação NIST 800-63B).
                options.Password.RequiredLength = 10;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;

                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.Lockout.AllowedForNewUsers = true;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<ClioDbContext>()
            .AddErrorDescriber<DescritorErrosIdentityPtBr>()
            .AddDefaultTokenProviders()
            .AddTokenProvider<LinkMagicoTokenProvider>(LinkMagicoTokenProvider.Nome);

        // Confirmação de e-mail e redefinição de senha: 3 horas. Link mágico: curto, configurável.
        services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromHours(3));
        services.AddOptions<LinkMagicoTokenProviderOptions>()
            .Configure<IOptions<OpcoesAutenticacao>>((o, a) => o.TokenLifespan = TimeSpan.FromMinutes(a.Value.MinutosLinkMagico));

        services.AddScoped<ServicoTokens>();
        services.AddScoped<ServicoAutenticacao>();
        services.AddScoped<Obras.ServicoObras>();
        services.AddScoped<Busca.ServicoBusca>();
        services.AddScoped<Catalogo.ServicoLancamentos>();
        services.AddScoped<Biblioteca.ServicoRegistros>();
        services.AddScoped<Biblioteca.ServicoBiblioteca>();
        services.AddScoped<Biblioteca.ServicoAnotacoes>();
        services.AddScoped<Calendario>();
        services.AddScoped<Estatisticas.ServicoTempo>();
        services.AddScoped<Contas.ServicoConta>();
        services.AddScoped<Contas.ServicoExportacao>();
        services.AddScoped<Contas.ServicoExclusao>();
        services.AddScoped<Idempotencia.ServicoIdempotencia>();
        services.AddSingleton<IValidadorTokenGoogle, ValidadorTokenGoogle>();

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<OpcoesAutenticacao>>((o, a) =>
            {
                var jwt = a.Value.Jwt;
                o.MapInboundClaims = false;
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Emissor,
                    ValidAudience = jwt.Audiencia,
                    IssuerSigningKey = ServicoTokens.ChaveDeAssinatura(jwt),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "sub",
                };
            });
        services.AddAuthorization();
    }

    /// <summary>
    /// Catálogos externos (docs/10 §3.5). Cada fonte só entra se estiver configurada: sem token, sem
    /// TMDB. Os clientes HTTP têm retry, timeout por tentativa e circuit breaker.
    /// </summary>
    private static void AddCatalogos(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddMemoryCache();
        services.AddOptions<Catalogo.OpcoesCatalogos>().BindConfiguration(Catalogo.OpcoesCatalogos.Secao);
        var opcoes = configuration.GetSection(Catalogo.OpcoesCatalogos.Secao).Get<Catalogo.OpcoesCatalogos>() ?? new();
        var versao = typeof(DependencyInjection).Assembly.GetName().Version?.ToString(2) ?? "1.0";

        if (opcoes.Tmdb.Configurado)
        {
            services.AddHttpClient<Catalogo.CatalogoTmdb>(http =>
                {
                    http.BaseAddress = new Uri(opcoes.Tmdb.UrlApi);
                    http.DefaultRequestHeaders.Authorization = new("Bearer", opcoes.Tmdb.TokenLeitura);
                    http.DefaultRequestHeaders.UserAgent.ParseAdd($"Clio/{versao}");
                })
                .AddStandardResilienceHandler(Resiliencia);
            services.AddTransient<Catalogo.ICatalogoExterno>(sp => sp.GetRequiredService<Catalogo.CatalogoTmdb>());
        }

        if (opcoes.OpenLibrary.Ativo)
        {
            var contato = opcoes.OpenLibrary.Contato.Trim();
            services.AddHttpClient<Catalogo.CatalogoOpenLibrary>(http =>
                {
                    http.BaseAddress = new Uri(opcoes.OpenLibrary.UrlApi);
                    http.DefaultRequestHeaders.UserAgent.ParseAdd(contato.Length > 0 ? $"Clio/{versao} ({contato})" : $"Clio/{versao}");
                })
                .AddStandardResilienceHandler(Resiliencia);
            services.AddTransient<Catalogo.ICatalogoExterno>(sp => sp.GetRequiredService<Catalogo.CatalogoOpenLibrary>());
        }
    }

    /// <summary>A busca espera no máximo 4 s: poucas tentativas curtas, e o circuito abre se a fonte cair.</summary>
    private static void Resiliencia(Microsoft.Extensions.Http.Resilience.HttpStandardResilienceOptions o)
    {
        o.AttemptTimeout.Timeout = TimeSpan.FromSeconds(3);
        o.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(8);
        o.Retry.MaxRetryAttempts = 1;
        o.Retry.Delay = TimeSpan.FromMilliseconds(200);
        o.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(30);
    }

    private static void AddImagens(this IServiceCollection services)
    {
        services.AddOptions<Imagens.OpcoesArmazenamento>()
            .BindConfiguration(Imagens.OpcoesArmazenamento.Secao)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<Imagens.IArmazenamento, Imagens.ArmazenamentoS3>();
        services.AddSingleton<Imagens.UrlsImagem>();
        services.AddScoped<Imagens.ServicoImagens>();
    }

    private static void AddEmail(this IServiceCollection services)
    {
        services.AddOptions<OpcoesEmail>()
            .BindConfiguration(OpcoesEmail.Secao)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IEnviadorEmail, SmtpEnviadorEmail>();
    }
}
