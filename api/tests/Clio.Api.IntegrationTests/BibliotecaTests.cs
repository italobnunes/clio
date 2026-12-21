using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static Clio.Api.IntegrationTests.Apoio;

namespace Clio.Api.IntegrationTests;

public sealed class BibliotecaTests(ClioApiFactory factory) : IClassFixture<ClioApiFactory>
{
    private static async Task<string> Obra(HttpClient client, object obra)
    {
        var resposta = await client.PostAsJsonAsync(new Uri("/v1/obras", UriKind.Relative), obra, Ct);
        return (await resposta.LerJsonAsync(HttpStatusCode.Created)).GetProperty("id").GetString()!;
    }

    private static Task<string> Livro(HttpClient client, string titulo, params string[] generos) =>
        Obra(client, new { tipo = "livro", titulo, totalPaginas = 100, generos, ignorarSemelhantes = true });

    private static async Task<JsonElement> Registrar(HttpClient client, string obraId, string status, object? data = null) =>
        await (await client.PostAsJsonAsync(new Uri("/v1/registros", UriKind.Relative), new { obraId, status, data }, Ct))
            .LerJsonAsync(HttpStatusCode.Created);

    private static async Task<JsonElement> Listar(HttpClient client, string consulta = "") =>
        await (await client.GetAsync(new Uri($"/v1/biblioteca{consulta}", UriKind.Relative), Ct)).LerJsonAsync();

    private static List<string> Titulos(JsonElement pagina) =>
        [.. pagina.GetProperty("itens").EnumerateArray().Select(i => i.GetProperty("obra").GetProperty("titulo").GetString()!)];

    private static int Contagem(JsonElement pagina, string status) =>
        pagina.GetProperty("contagem").EnumerateArray().Single(c => c.GetProperty("status").GetString() == status).GetProperty("total").GetInt32();

    [Fact]
    public async Task Lista_por_aba_com_contagem_de_todas()
    {
        var client = await factory.ClienteAutenticadoAsync();
        await Registrar(client, await Livro(client, "Odisseia"), "em_curso");
        await Registrar(client, await Livro(client, "Eneida"), "em_curso");
        await Registrar(client, await Livro(client, "Teogonia"), "desejado");
        await Registrar(client, await Obra(client, new { tipo = "filme", titulo = "Ben-Hur", ignorarSemelhantes = true }), "concluido");

        var pagina = await Listar(client);

        Assert.Equal(["Eneida", "Odisseia"], Titulos(pagina)); // em curso, o que mexeu por último primeiro
        Assert.Equal(2, Contagem(pagina, "em_curso"));
        Assert.Equal(1, Contagem(pagina, "desejado"));
        Assert.Equal(1, Contagem(pagina, "concluido"));
        Assert.Equal(0, Contagem(pagina, "abandonado"));
        Assert.Equal(["em_curso", "em_pausa", "desejado", "concluido", "abandonado"],
            pagina.GetProperty("contagem").EnumerateArray().Select(c => c.GetProperty("status").GetString()));

        var livros = await Listar(client, "?acervo=livro&status=concluido");
        Assert.Empty(Titulos(livros));
        Assert.Equal(0, Contagem(livros, "concluido"));
        Assert.Equal(["Ben-Hur"], Titulos(await Listar(client, "?acervo=filme&status=concluido")));
    }

    [Fact]
    public async Task Item_traz_progresso_e_dados_do_cartao()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var serie = await Obra(client, new
        {
            tipo = "serie",
            titulo = "Spartacus",
            situacaoPublicacao = "finalizada",
            temporadas = new[] { new { numero = 1, totalEpisodios = 13 }, new { numero = 2, totalEpisodios = 10 } },
            ignorarSemelhantes = true,
        });
        var registro = await Registrar(client, serie, "em_curso");
        await client.PostAsJsonAsync(new Uri($"/v1/registros/{registro.GetProperty("id").GetString()}/progresso", UriKind.Relative), new { valor = 14 }, Ct);

        var item = (await Listar(client, "?acervo=serie")).GetProperty("itens")[0];

        Assert.Equal(registro.GetProperty("id").GetString(), item.GetProperty("registroId").GetString());
        Assert.Equal(2, item.GetProperty("obra").GetProperty("temporadas").GetArrayLength());
        Assert.Equal("finalizada", item.GetProperty("obra").GetProperty("situacaoPublicacao").GetString());
        Assert.Equal(1, item.GetProperty("ciclo").GetInt32());
        var progresso = item.GetProperty("progresso");
        Assert.Equal(14, progresso.GetProperty("valor").GetInt32());
        Assert.Equal(2, progresso.GetProperty("proximo").GetProperty("temporada").GetInt32());
        Assert.Equal(2, progresso.GetProperty("proximo").GetProperty("episodio").GetInt32());
    }

    [Fact]
    public async Task Filtra_por_genero_e_ano_e_oferece_as_opcoes_do_acervo()
    {
        var client = await factory.ClienteAutenticadoAsync();
        await Registrar(client, await Livro(client, "Antígona", "drama"), "concluido", new { valor = "2019-01-01", precisao = "ano" });
        await Registrar(client, await Livro(client, "Medeia", "drama"), "concluido", new { valor = "2023-05-01", precisao = "mes" });
        await Registrar(client, await Livro(client, "Os Persas", "historia"), "concluido", new { valor = "2023-06-10", precisao = "dia" });

        var todos = await Listar(client, "?status=concluido");
        Assert.Equal(["Os Persas", "Medeia", "Antígona"], Titulos(todos)); // o que terminou por último primeiro
        Assert.Equal([2023, 2019], todos.GetProperty("anos").EnumerateArray().Select(a => a.GetInt32()));
        Assert.Equal(["drama", "historia"],
            todos.GetProperty("generos").EnumerateArray().Select(g => g.GetProperty("slug").GetString()).Order());

        Assert.Equal(["Medeia", "Antígona"], Titulos(await Listar(client, "?status=concluido&genero=drama")));
        Assert.Equal(["Os Persas", "Medeia"], Titulos(await Listar(client, "?status=concluido&ano=2023")));
        var ambos = await Listar(client, "?status=concluido&genero=drama&ano=2023");
        Assert.Equal(["Medeia"], Titulos(ambos));
        Assert.Equal(1, Contagem(ambos, "concluido"));
        Assert.Equal(["Antígona", "Medeia", "Os Persas"], Titulos(await Listar(client, "?status=concluido&ordem=titulo")));
    }

    [Fact]
    public async Task Pagina_sem_repetir_itens()
    {
        var client = await factory.ClienteAutenticadoAsync();
        for (var i = 1; i <= 5; i++)
        {
            await Registrar(client, await Livro(client, $"Fragmento {i}"), "desejado");
        }

        var primeira = await Listar(client, "?status=desejado&tamanho=2&ordem=titulo");
        var terceira = await Listar(client, "?status=desejado&tamanho=2&ordem=titulo&pagina=3");

        Assert.Equal(["Fragmento 1", "Fragmento 2"], Titulos(primeira));
        Assert.True(primeira.GetProperty("temMais").GetBoolean());
        Assert.Equal(["Fragmento 5"], Titulos(terceira));
        Assert.False(terceira.GetProperty("temMais").GetBoolean());
    }

    [Fact]
    public async Task So_mostra_a_biblioteca_de_quem_pede()
    {
        var dona = await factory.ClienteAutenticadoAsync();
        var outra = await factory.ClienteAutenticadoAsync("Aspásia");
        await Registrar(dona, await Livro(dona, "Diálogos"), "em_curso");

        var pagina = await Listar(outra);

        Assert.Empty(Titulos(pagina));
        Assert.Equal(0, Contagem(pagina, "em_curso"));
    }

    [Theory]
    [InlineData("?acervo=pergaminho")]
    [InlineData("?status=lendo")]
    [InlineData("?ordem=autor")]
    [InlineData("?tamanho=500")]
    [InlineData("?pagina=0")]
    public async Task Filtros_invalidos_dao_400(string consulta)
    {
        var client = await factory.ClienteAutenticadoAsync();

        var resposta = await client.GetAsync(new Uri($"/v1/biblioteca{consulta}", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Sem_sessao_da_401()
    {
        var resposta = await factory.CreateClient().GetAsync(new Uri("/v1/biblioteca", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }
}
