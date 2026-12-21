using Clio.Infrastructure.Autenticacao;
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
        return services;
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
        services.AddScoped<Biblioteca.ServicoRegistros>();
        services.AddScoped<Biblioteca.ServicoBiblioteca>();
        services.AddScoped<Biblioteca.ServicoAnotacoes>();
        services.AddScoped<Idempotencia.ServicoIdempotencia>();
        // Catálogos externos (ICatalogoExterno) entram aqui na entrega 1.10.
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
