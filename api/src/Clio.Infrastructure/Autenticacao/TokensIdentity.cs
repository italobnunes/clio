using Clio.Infrastructure.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Clio.Infrastructure.Autenticacao;

/// <summary>Provedor de token do link mágico, com validade própria (curta).</summary>
public sealed class LinkMagicoTokenProvider(
    IDataProtectionProvider dataProtectionProvider,
    IOptions<LinkMagicoTokenProviderOptions> options,
    ILogger<DataProtectorTokenProvider<Usuario>> logger)
    : DataProtectorTokenProvider<Usuario>(dataProtectionProvider, options, logger)
{
    public const string Nome = "LinkMagico";
    public const string Proposito = "entrar-com-link";
}

public sealed class LinkMagicoTokenProviderOptions : DataProtectionTokenProviderOptions
{
    public LinkMagicoTokenProviderOptions()
    {
        Name = LinkMagicoTokenProvider.Nome;
        TokenLifespan = TimeSpan.FromMinutes(15);
    }
}

/// <summary>Mensagens de erro do Identity em pt-BR (só as que a política de senha/e-mail pode gerar).</summary>
public sealed class DescritorErrosIdentityPtBr : IdentityErrorDescriber
{
    public override IdentityError PasswordTooShort(int length) =>
        new() { Code = nameof(PasswordTooShort), Description = $"A senha precisa ter pelo menos {length} caracteres." };

    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) =>
        new() { Code = nameof(PasswordRequiresUniqueChars), Description = $"A senha precisa ter pelo menos {uniqueChars} caracteres diferentes." };

    public override IdentityError InvalidEmail(string? email) =>
        new() { Code = nameof(InvalidEmail), Description = "E-mail inválido." };

    public override IdentityError DuplicateEmail(string email) =>
        new() { Code = nameof(DuplicateEmail), Description = "Já existe uma conta com este e-mail." };

    public override IdentityError DuplicateUserName(string userName) =>
        new() { Code = nameof(DuplicateUserName), Description = "Já existe uma conta com este e-mail." };

    public override IdentityError InvalidToken() =>
        new() { Code = nameof(InvalidToken), Description = "Link inválido ou expirado." };

    public override IdentityError LoginAlreadyAssociated() =>
        new() { Code = nameof(LoginAlreadyAssociated), Description = "Esta conta externa já está vinculada a outro usuário." };
}

/// <summary>Tokens do Identity viajam em URLs: codificação Base64Url.</summary>
public static class CodificacaoToken
{
    public static string Codificar(string token) =>
        Microsoft.AspNetCore.WebUtilities.WebEncoders.Base64UrlEncode(System.Text.Encoding.UTF8.GetBytes(token));

    public static string? Decodificar(string? tokenCodificado)
    {
        if (string.IsNullOrWhiteSpace(tokenCodificado))
        {
            return null;
        }

        try
        {
            return System.Text.Encoding.UTF8.GetString(Microsoft.AspNetCore.WebUtilities.WebEncoders.Base64UrlDecode(tokenCodificado));
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
