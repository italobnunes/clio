using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static Clio.Api.IntegrationTests.Apoio;

namespace Clio.Api.IntegrationTests;

public sealed class AnotacoesTests(ClioApiFactory factory) : IClassFixture<ClioApiFactory>
{
    private static async Task<(string ObraId, string RegistroId)> LivroNaBiblioteca(HttpClient client, string status = "em_curso")
    {
        var obra = await (await client.PostAsJsonAsync(new Uri("/v1/obras", UriKind.Relative),
            new { tipo = "livro", titulo = $"Livro {Guid.NewGuid():N}", totalPaginas = 300, ignorarSemelhantes = true }, Ct))
            .LerJsonAsync(HttpStatusCode.Created);
        var obraId = obra.GetProperty("id").GetString()!;
        var registro = await (await client.PostAsJsonAsync(new Uri("/v1/registros", UriKind.Relative), new { obraId, status }, Ct))
            .LerJsonAsync(HttpStatusCode.Created);
        return (obraId, registro.GetProperty("id").GetString()!);
    }

    private static Task<HttpResponseMessage> Anotar(HttpClient client, string registroId, object corpo) =>
        client.PostAsJsonAsync(new Uri($"/v1/registros/{registroId}/anotacoes", UriKind.Relative), corpo, Ct);

    private static Task<HttpResponseMessage> Progresso(HttpClient client, string registroId, int valor) =>
        client.PostAsJsonAsync(new Uri($"/v1/registros/{registroId}/progresso", UriKind.Relative), new { valor }, Ct);

    private static Task<HttpResponseMessage> Status(HttpClient client, string registroId, string para) =>
        client.PostAsJsonAsync(new Uri($"/v1/registros/{registroId}/transicoes", UriKind.Relative), new { para }, Ct);

    private static async Task<JsonElement> Listar(HttpClient client, string obraId) =>
        await (await client.GetAsync(new Uri($"/v1/obras/{obraId}/anotacoes", UriKind.Relative), Ct)).LerJsonAsync();

    private static string? Selo(JsonElement anotacao) =>
        anotacao.GetProperty("selo").ValueKind == JsonValueKind.Null ? null : anotacao.GetProperty("selo").GetString();

    [Fact]
    public async Task Anotacao_durante_fica_ancorada_no_ponto_atual()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var (obraId, registroId) = await LivroNaBiblioteca(client);
        await Progresso(client, registroId, 140);

        var anotacao = await (await Anotar(client, registroId, new { tipo = "durante", texto = "**Heitor** e _Andrômaca_." }))
            .LerJsonAsync(HttpStatusCode.Created);

        Assert.Equal("paginas", anotacao.GetProperty("ancora").GetProperty("modo").GetString());
        Assert.Equal(140, anotacao.GetProperty("ancora").GetProperty("valor").GetInt32());
        Assert.Equal("**Heitor** e _Andrômaca_.", anotacao.GetProperty("texto").GetString());
        Assert.Equal("privada", anotacao.GetProperty("visibilidade").GetString());
        Assert.Equal(1, anotacao.GetProperty("ciclo").GetInt32());
        Assert.Null(Selo(anotacao));
        Assert.False(anotacao.GetProperty("editada").GetBoolean());

        var lista = await Listar(client, obraId);
        Assert.Equal(registroId, lista.GetProperty("registroId").GetString());
        Assert.Equal("auto_concluidas", lista.GetProperty("modoSpoiler").GetString());
        Assert.Single(lista.GetProperty("anotacoes").EnumerateArray());
    }

    [Fact]
    public async Task Anotacao_a_frente_do_progresso_fica_selada_e_abre_ao_chegar_la()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var (obraId, registroId) = await LivroNaBiblioteca(client);
        await Progresso(client, registroId, 50);
        await Anotar(client, registroId, new { tipo = "durante", texto = "O que acontece na p. 200.", ancora = new { modo = "paginas", valor = 200 } });
        await Anotar(client, registroId, new { tipo = "durante", texto = "Cuidado: Pátroclo.", spoiler = true });

        var lista = (await Listar(client, obraId)).GetProperty("anotacoes").EnumerateArray().ToList();
        Assert.Equal(["spoiler", "a_frente"], lista.Select(Selo)); // pela âncora: p. 50 antes da p. 200

        await Progresso(client, registroId, 200);
        lista = [.. (await Listar(client, obraId)).GetProperty("anotacoes").EnumerateArray()];
        Assert.Equal(["spoiler", null], lista.Select(Selo));

        await Status(client, registroId, "concluido");
        lista = [.. (await Listar(client, obraId)).GetProperty("anotacoes").EnumerateArray()];
        Assert.All(lista, a => Assert.Null(Selo(a)));
    }

    [Fact]
    public async Task Modo_de_spoiler_vem_das_preferencias()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var (obraId, registroId) = await LivroNaBiblioteca(client, "concluido");
        await Anotar(client, registroId, new { tipo = "final", texto = "Termina com o funeral de Heitor.", spoiler = true });

        Assert.Null(Selo((await Listar(client, obraId)).GetProperty("anotacoes")[0]));

        var preferencias = await (await client.PutAsJsonAsync(new Uri("/v1/eu/preferencias", UriKind.Relative), new { modoSpoiler = "sempre_ocultar" }, Ct))
            .LerJsonAsync();
        Assert.Equal("sempre_ocultar", preferencias.GetProperty("modoSpoiler").GetString());
        Assert.Equal("escuro", preferencias.GetProperty("tema").GetString()); // o que não veio fica como estava

        var lista = await Listar(client, obraId);
        Assert.Equal("sempre_ocultar", lista.GetProperty("modoSpoiler").GetString());
        Assert.Equal("spoiler", Selo(lista.GetProperty("anotacoes")[0]));
    }

    [Fact]
    public async Task Releitura_sela_o_que_foi_escrito_adiante_na_primeira()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var (obraId, registroId) = await LivroNaBiblioteca(client);
        await Progresso(client, registroId, 280);
        await Anotar(client, registroId, new { tipo = "durante", texto = "O resgate do corpo." });
        await Status(client, registroId, "concluido");
        await Anotar(client, registroId, new { tipo = "final", texto = "Uma das maiores." });
        await client.PostAsJsonAsync(new Uri($"/v1/registros/{registroId}/ciclos", UriKind.Relative), new { }, Ct);
        await Progresso(client, registroId, 20);
        await Anotar(client, registroId, new { tipo = "durante", texto = "Começando de novo." });

        var lista = (await Listar(client, obraId)).GetProperty("anotacoes").EnumerateArray().ToList();

        // 2ª leitura primeiro; na 1ª, a final no topo.
        Assert.Equal([2, 1, 1], lista.Select(a => a.GetProperty("ciclo").GetInt32()));
        Assert.Equal(["durante", "final", "durante"], lista.Select(a => a.GetProperty("tipo").GetString()));
        Assert.Equal([null, "a_frente", "a_frente"], lista.Select(Selo));
    }

    [Fact]
    public async Task Final_so_depois_de_concluir_e_uma_por_ciclo()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var (_, registroId) = await LivroNaBiblioteca(client);

        Assert.Equal(HttpStatusCode.BadRequest, (await Anotar(client, registroId, new { tipo = "final", texto = "Cedo demais." })).StatusCode);

        await Status(client, registroId, "concluido");
        Assert.Equal(HttpStatusCode.Created, (await Anotar(client, registroId, new { tipo = "final", texto = "Resenha." })).StatusCode);
        var segunda = await Anotar(client, registroId, new { tipo = "final", texto = "Outra." });
        Assert.True((await segunda.LerJsonAsync(HttpStatusCode.BadRequest)).GetProperty("errors").TryGetProperty("tipo", out _));
    }

    [Theory]
    [InlineData("", null, null)]
    [InlineData("x", "paginas", 301)]
    [InlineData("x", "episodios", 1)]
    public async Task Texto_ou_ancora_invalidos_dao_400(string texto, string? modo, int? valor)
    {
        var client = await factory.ClienteAutenticadoAsync();
        var (_, registroId) = await LivroNaBiblioteca(client);
        object corpo = modo is null
            ? new { tipo = "durante", texto }
            : new { tipo = "durante", texto, ancora = new { modo, valor } };

        Assert.Equal(HttpStatusCode.BadRequest, (await Anotar(client, registroId, corpo)).StatusCode);
    }

    [Fact]
    public async Task Texto_acima_do_limite_da_400()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var (_, registroId) = await LivroNaBiblioteca(client);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await Anotar(client, registroId, new { tipo = "durante", texto = new string('a', 1_001) })).StatusCode);
    }

    [Fact]
    public async Task Editar_e_remover()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var (obraId, registroId) = await LivroNaBiblioteca(client);
        var id = (await (await Anotar(client, registroId, new { tipo = "durante", texto = "Rascunho." })).LerJsonAsync(HttpStatusCode.Created))
            .GetProperty("id").GetString();

        var editada = await (await client.PatchAsJsonAsync(new Uri($"/v1/anotacoes/{id}", UriKind.Relative), new { texto = "Versão final.", spoiler = true }, Ct))
            .LerJsonAsync();
        Assert.Equal("Versão final.", editada.GetProperty("texto").GetString());
        Assert.True(editada.GetProperty("spoiler").GetBoolean());
        Assert.True(editada.GetProperty("editada").GetBoolean());

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(new Uri($"/v1/anotacoes/{id}", UriKind.Relative), Ct)).StatusCode);
        Assert.Empty((await Listar(client, obraId)).GetProperty("anotacoes").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync(new Uri($"/v1/anotacoes/{id}", UriKind.Relative), Ct)).StatusCode);
    }

    [Fact]
    public async Task Anotacoes_alheias_nao_existem_para_quem_pede()
    {
        var dona = await factory.ClienteAutenticadoAsync();
        var outra = await factory.ClienteAutenticadoAsync("Aspásia");
        var (obraId, registroId) = await LivroNaBiblioteca(dona);
        var id = (await (await Anotar(dona, registroId, new { tipo = "durante", texto = "Minha." })).LerJsonAsync(HttpStatusCode.Created))
            .GetProperty("id").GetString();

        Assert.Equal(HttpStatusCode.NotFound, (await outra.GetAsync(new Uri($"/v1/obras/{obraId}/anotacoes", UriKind.Relative), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Anotar(outra, registroId, new { tipo = "durante", texto = "Intrusa." })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await outra.PatchAsJsonAsync(new Uri($"/v1/anotacoes/{id}", UriKind.Relative), new { texto = "Mudei." }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outra.DeleteAsync(new Uri($"/v1/anotacoes/{id}", UriKind.Relative), Ct)).StatusCode);
    }

    [Fact]
    public async Task Tirar_da_biblioteca_apaga_as_anotacoes()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var (obraId, registroId) = await LivroNaBiblioteca(client);
        await Anotar(client, registroId, new { tipo = "durante", texto = "Vai sumir." });

        await client.DeleteAsync(new Uri($"/v1/registros/{registroId}", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(new Uri($"/v1/obras/{obraId}/anotacoes", UriKind.Relative), Ct)).StatusCode);
    }

    [Fact]
    public async Task Mesma_chave_nao_duplica_a_anotacao()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var (obraId, registroId) = await LivroNaBiblioteca(client);
        var chave = Guid.NewGuid().ToString();

        for (var i = 0; i < 2; i++)
        {
            using var requisicao = new HttpRequestMessage(HttpMethod.Post, new Uri($"/v1/registros/{registroId}/anotacoes", UriKind.Relative))
            {
                Content = JsonContent.Create(new { tipo = "durante", texto = "Uma vez só." }),
            };
            requisicao.Headers.Add("Idempotency-Key", chave);
            Assert.Equal(HttpStatusCode.Created, (await client.SendAsync(requisicao, Ct)).StatusCode);
        }

        Assert.Single((await Listar(client, obraId)).GetProperty("anotacoes").EnumerateArray());
    }
}
