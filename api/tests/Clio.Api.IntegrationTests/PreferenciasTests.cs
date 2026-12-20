using System.Net;
using System.Net.Http.Json;
using static Clio.Api.IntegrationTests.Apoio;

namespace Clio.Api.IntegrationTests;

public sealed class PreferenciasTests(ClioApiFactory factory) : IClassFixture<ClioApiFactory>
{
    private static readonly Uri Preferencias = new("/v1/eu/preferencias", UriKind.Relative);

    [Fact]
    public async Task Conta_nova_tem_tema_escuro_por_padrao()
    {
        var client = await factory.ClienteAutenticadoAsync();

        var corpo = await (await client.GetAsync(Preferencias, Ct)).LerJsonAsync();

        Assert.Equal("escuro", corpo.GetProperty("tema").GetString());
    }

    [Theory]
    [InlineData("claro")]
    [InlineData("sistema")]
    [InlineData("escuro")]
    public async Task Alterar_tema_persiste(string tema)
    {
        var client = await factory.ClienteAutenticadoAsync();

        var alterado = await (await client.PutAsJsonAsync(Preferencias, new { tema }, Ct)).LerJsonAsync();
        var relido = await (await client.GetAsync(Preferencias, Ct)).LerJsonAsync();

        Assert.Equal(tema, alterado.GetProperty("tema").GetString());
        Assert.Equal(tema, relido.GetProperty("tema").GetString());
    }

    [Fact]
    public async Task Alterar_duas_vezes_atualiza_a_mesma_preferencia()
    {
        var client = await factory.ClienteAutenticadoAsync();

        await client.PutAsJsonAsync(Preferencias, new { tema = "claro" }, Ct);
        await client.PutAsJsonAsync(Preferencias, new { tema = "sistema" }, Ct);

        var relido = await (await client.GetAsync(Preferencias, Ct)).LerJsonAsync();
        Assert.Equal("sistema", relido.GetProperty("tema").GetString());
    }

    [Theory]
    [InlineData("\"roxo\"")]
    [InlineData("99")]
    public async Task Tema_invalido_retorna_400(string temaJson)
    {
        var client = await factory.ClienteAutenticadoAsync();
        using var corpo = new StringContent($$"""{"tema": {{temaJson}}}""", System.Text.Encoding.UTF8, "application/json");

        var resposta = await client.PutAsync(Preferencias, corpo, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Preferencias_de_um_usuario_nao_afetam_outro()
    {
        var ana = await factory.ClienteAutenticadoAsync("Ana");
        var bia = await factory.ClienteAutenticadoAsync("Bia");

        await ana.PutAsJsonAsync(Preferencias, new { tema = "claro" }, Ct);

        var daBia = await (await bia.GetAsync(Preferencias, Ct)).LerJsonAsync();
        Assert.Equal("escuro", daBia.GetProperty("tema").GetString());
    }

    [Fact]
    public async Task Sem_autenticacao_retorna_401()
    {
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Preferencias, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutAsJsonAsync(Preferencias, new { tema = "claro" }, Ct)).StatusCode);
    }
}
