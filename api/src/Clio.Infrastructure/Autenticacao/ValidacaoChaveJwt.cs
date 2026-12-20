using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Clio.Infrastructure.Autenticacao;

/// <summary>
/// Impede a API de subir fora do desenvolvimento com uma chave JWT que está no repositório.
/// Quem conhece a chave consegue assinar tokens válidos para qualquer usuário.
/// </summary>
public sealed class ValidacaoChaveJwt(IHostEnvironment ambiente) : IValidateOptions<OpcoesAutenticacao>
{
    /// <summary>A mesma chave de appsettings.Development.json. Pública: nunca serve fora do dev.</summary>
    public const string ChaveDeDesenvolvimento = "chave-de-desenvolvimento-local-nao-usar-em-producao";

    /// <summary>Ambientes em que a chave pública é aceitável (máquina local e testes automatizados).</summary>
    private static readonly string[] AmbientesLocais = [Environments.Development, "Testing"];

    public ValidateOptionsResult Validate(string? name, OpcoesAutenticacao options)
    {
        var ambienteLocal = AmbientesLocais.Any(a => ambiente.IsEnvironment(a));
        if (!ambienteLocal && string.Equals(options.Jwt.Chave, ChaveDeDesenvolvimento, StringComparison.Ordinal))
        {
            return ValidateOptionsResult.Fail(
                $"Autenticacao:Jwt:Chave está com a chave de desenvolvimento, que é pública, no ambiente '{ambiente.EnvironmentName}'. " +
                "Defina uma chave própria (variável de ambiente Autenticacao__Jwt__Chave ou cofre de segredos).");
        }

        return ValidateOptionsResult.Success;
    }
}
