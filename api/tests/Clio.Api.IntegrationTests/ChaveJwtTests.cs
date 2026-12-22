using System.Text.Json;
using Clio.Infrastructure.Autenticacao;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;

namespace Clio.Api.IntegrationTests;

/// <summary>A chave JWT de desenvolvimento está no repositório: fora do dev, a API não pode subir com ela.</summary>
public sealed class ChaveJwtTests
{
    private const string ChaveDeProducao = "uma-chave-de-producao-qualquer-com-mais-de-32-caracteres";

    [Theory]
    [InlineData("Production", ValidacaoChaveJwt.ChaveDeDesenvolvimento, false)]
    [InlineData("Staging", ValidacaoChaveJwt.ChaveDeDesenvolvimento, false)]
    [InlineData("Development", ValidacaoChaveJwt.ChaveDeDesenvolvimento, true)]
    [InlineData("Testing", ValidacaoChaveJwt.ChaveDeDesenvolvimento, true)]
    [InlineData("Production", ChaveDeProducao, true)]
    public void Chave_de_desenvolvimento_so_e_aceita_em_ambiente_local(string ambiente, string chave, bool aceita)
    {
        var validador = new ValidacaoChaveJwt(new HostingEnvironment { EnvironmentName = ambiente });

        var resultado = validador.Validate(null, new OpcoesAutenticacao { Jwt = new OpcoesJwt { Chave = chave } });

        Assert.Equal(aceita, resultado.Succeeded);
    }

    [Fact]
    public void Api_em_producao_nao_sobe_com_a_chave_de_desenvolvimento()
    {
        using var factory = new FabricaProducao(ValidacaoChaveJwt.ChaveDeDesenvolvimento);

        var erro = Record.Exception(() => factory.CreateClient());

        Assert.NotNull(erro);
        Assert.Contains("chave de desenvolvimento", erro.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Api_em_producao_sobe_com_chave_propria()
    {
        using var factory = new FabricaProducao(ChaveDeProducao);

        using var client = factory.CreateClient();

        Assert.NotNull(client);
    }

    [Fact]
    public void Constante_bate_com_o_appsettings_de_desenvolvimento()
    {
        var caminho = Path.Combine(RaizDaApi(), "src", "Clio.Api", "appsettings.Development.json");
        using var json = JsonDocument.Parse(File.ReadAllText(caminho));

        var chave = json.RootElement.GetProperty("Autenticacao").GetProperty("Jwt").GetProperty("Chave").GetString();

        Assert.Equal(ValidacaoChaveJwt.ChaveDeDesenvolvimento, chave);
    }

    private static string RaizDaApi()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Clio.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Clio.slnx não encontrado acima da pasta de saída dos testes.");
    }

    /// <summary>Sobe a API como Production, sem banco: a validação acontece antes de qualquer acesso a dados.</summary>
    private sealed class FabricaProducao(string chave) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(Environments.Production);
            builder.UseSetting("ConnectionStrings:Clio", "Host=localhost;Database=nao-usado");
            builder.UseSetting("Autenticacao:Jwt:Chave", chave);
            builder.UseSetting("Autenticacao:UrlWeb", "https://clio.example");
            builder.UseSetting("Email:SmtpHost", "smtp.example");
            builder.UseSetting("Email:SmtpSenha", "re_segredo");
            builder.UseSetting("Armazenamento:Endpoint", "https://conta.r2.example");
            builder.UseSetting("Armazenamento:Bucket", "clio");
            builder.UseSetting("Armazenamento:ChaveAcesso", "chave");
            builder.UseSetting("Armazenamento:ChaveSecreta", "segredo");
            builder.UseSetting("Armazenamento:UrlPublica", "https://imagens.clio.example");
            builder.UseSetting("Jobs:Ativo", "false"); // o servidor do Hangfire esperaria pelo banco, que aqui não existe
        }
    }
}
