using Clio.Infrastructure.Identity;
using Clio.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Clio.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Clio")
            ?? throw new InvalidOperationException("Connection string 'Clio' não configurada.");

        services.AddDbContext<ClioDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations"))
            .UseSnakeCaseNamingConvention());

        // Necessário para os tokens do Identity (confirmação de e-mail, magic link, redefinição de senha).
        // Em produção, as chaves precisam ser persistidas (ver docs/10 §8).
        services.AddDataProtection();

        services
            .AddIdentityCore<Usuario>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.SignIn.RequireConfirmedEmail = true;
                options.Password.RequiredLength = 10;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.MaxFailedAccessAttempts = 5;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<ClioDbContext>()
            .AddDefaultTokenProviders();

        return services;
    }
}
