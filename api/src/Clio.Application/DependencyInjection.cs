using Microsoft.Extensions.DependencyInjection;

namespace Clio.Application;

public static class DependencyInjection
{
    /// <summary>Casos de uso por módulo serão registrados aqui.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services) => services;
}
