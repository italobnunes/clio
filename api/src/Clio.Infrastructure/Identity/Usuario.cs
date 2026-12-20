using Microsoft.AspNetCore.Identity;

namespace Clio.Infrastructure.Identity;

/// <summary>Conta de acesso (ASP.NET Core Identity). Dados de perfil ficam na entidade "perfil".</summary>
public sealed class Usuario : IdentityUser<Guid>
{
    public DateTimeOffset CriadoEm { get; set; } = DateTimeOffset.UtcNow;
}
