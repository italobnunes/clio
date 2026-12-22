using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Clio.Infrastructure.Email;

/// <summary>
/// Fora do dev e dos testes, o e-mail precisa ir por um provedor de verdade (T5: Resend, por SMTP
/// em smtp.resend.com:587, usuário "resend" e a chave da API como senha). Sem isso, nenhum link de
/// confirmação, de entrada ou de redefinição de senha chega, e ninguém entra no beta: melhor não subir.
/// </summary>
public sealed class ValidacaoEmailProducao(IHostEnvironment ambiente) : IValidateOptions<OpcoesEmail>
{
    private static readonly string[] AmbientesLocais = [Environments.Development, "Testing"];

    public ValidateOptionsResult Validate(string? name, OpcoesEmail options)
    {
        if (AmbientesLocais.Any(a => ambiente.IsEnvironment(a)))
        {
            return ValidateOptionsResult.Success;
        }

        var erros = new List<string>();
        if (options.SmtpHost is "localhost" or "127.0.0.1" or "mailpit")
        {
            erros.Add("Email:SmtpHost aponta para o Mailpit local.");
        }

        if (!options.SmtpTls)
        {
            erros.Add("Email:SmtpTls precisa estar ligado (STARTTLS).");
        }

        if (string.IsNullOrWhiteSpace(options.SmtpUsuario) || string.IsNullOrWhiteSpace(options.SmtpSenha))
        {
            erros.Add("Email:SmtpUsuario e Email:SmtpSenha são obrigatórios (a senha vai em segredo, nunca no repositório).");
        }

        if (options.Remetente.EndsWith(".local", StringComparison.OrdinalIgnoreCase))
        {
            erros.Add("Email:Remetente precisa ser de um domínio verificado no provedor.");
        }

        return erros.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(erros.Select(e => $"{e} (ambiente '{ambiente.EnvironmentName}')"));
    }
}
