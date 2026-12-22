using Clio.Infrastructure.Email;
using Microsoft.Extensions.Hosting.Internal;

namespace Clio.Api.IntegrationTests;

/// <summary>Fora do dev, a API não sobe com o e-mail apontando para o Mailpit (entrega 1.15, T5).</summary>
public sealed class EmailProducaoTests
{
    private static OpcoesEmail Resend() => new()
    {
        Remetente = "nao-responda@clio.example",
        SmtpHost = "smtp.resend.com",
        SmtpPorta = 587,
        SmtpUsuario = "resend",
        SmtpSenha = "re_segredo",
        SmtpTls = true,
    };

    private static OpcoesEmail Mailpit() => new()
    {
        Remetente = "nao-responda@clio.local",
        SmtpHost = "localhost",
        SmtpPorta = 1025,
        SmtpTls = false,
    };

    [Theory]
    [InlineData("Production", true, true)]
    [InlineData("Production", false, false)]
    [InlineData("Staging", false, false)]
    [InlineData("Development", false, true)]
    [InlineData("Testing", false, true)]
    public void Mailpit_so_vale_em_ambiente_local(string ambiente, bool provedor, bool aceita)
    {
        var validador = new ValidacaoEmailProducao(new HostingEnvironment { EnvironmentName = ambiente });

        var resultado = validador.Validate(null, provedor ? Resend() : Mailpit());

        Assert.Equal(aceita, resultado.Succeeded);
    }

    [Fact]
    public void Producao_sem_senha_explica_o_que_falta()
    {
        var validador = new ValidacaoEmailProducao(new HostingEnvironment { EnvironmentName = "Production" });
        var opcoes = Resend();
        opcoes.SmtpSenha = null;

        var resultado = validador.Validate(null, opcoes);

        Assert.False(resultado.Succeeded);
        Assert.Contains("SmtpSenha", resultado.FailureMessage, StringComparison.Ordinal);
    }
}
