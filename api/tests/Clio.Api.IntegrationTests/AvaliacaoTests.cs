using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static Clio.Api.IntegrationTests.Apoio;

namespace Clio.Api.IntegrationTests;

/// <summary>Ritual de encerramento: nota, favorito, onde consumiu e término (docs/04 §1.4 e §5).</summary>
public sealed class AvaliacaoTests(ClioApiFactory factory) : IClassFixture<ClioApiFactory>
{
    private static async Task<(string ObraId, string RegistroId)> NaBiblioteca(
        HttpClient client, string status = "concluido", string tipo = "livro", object? data = null)
    {
        object corpoObra = tipo == "livro"
            ? new { tipo, titulo = $"Livro {Guid.NewGuid():N}", totalPaginas = 300, ignorarSemelhantes = true }
            : new { tipo, titulo = $"Filme {Guid.NewGuid():N}", duracaoMin = 120, ignorarSemelhantes = true };
        var obra = await (await client.PostAsJsonAsync(new Uri("/v1/obras", UriKind.Relative), corpoObra, Ct))
            .LerJsonAsync(HttpStatusCode.Created);
        var obraId = obra.GetProperty("id").GetString()!;
        var registro = await (await client.PostAsJsonAsync(new Uri("/v1/registros", UriKind.Relative), new { obraId, status, data }, Ct))
            .LerJsonAsync(HttpStatusCode.Created);
        return (obraId, registro.GetProperty("id").GetString()!);
    }

    private static Task<HttpResponseMessage> Put(HttpClient client, string registroId, string recurso, object corpo) =>
        client.PutAsJsonAsync(new Uri($"/v1/registros/{registroId}/{recurso}", UriKind.Relative), corpo, Ct);

    private static async Task<JsonElement> Biblioteca(HttpClient client, string consulta) =>
        await (await client.GetAsync(new Uri($"/v1/biblioteca?status=concluido&{consulta}", UriKind.Relative), Ct)).LerJsonAsync();

    private static List<string> Titulos(JsonElement pagina) =>
        [.. pagina.GetProperty("itens").EnumerateArray().Select(i => i.GetProperty("obra").GetProperty("titulo").GetString()!)];

    [Fact]
    public async Task Nota_aparece_no_registro_e_nota_cinco_e_aclamado()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var (_, registroId) = await NaBiblioteca(client);

        var registro = await (await Put(client, registroId, "nota", new { nota = 4.5 })).LerJsonAsync();
        Assert.Equal(4.5m, registro.GetProperty("nota").GetDecimal());
        Assert.False(registro.GetProperty("aclamado").GetBoolean());

        registro = await (await Put(client, registroId, "nota", new { nota = 5 })).LerJsonAsync();
        Assert.True(registro.GetProperty("aclamado").GetBoolean());

        registro = await (await Put(client, registroId, "nota", new { nota = (decimal?)null })).LerJsonAsync();
        Assert.Equal(JsonValueKind.Null, registro.GetProperty("nota").ValueKind);
        Assert.False(registro.GetProperty("aclamado").GetBoolean());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3.3)]
    [InlineData(6)]
    public async Task Nota_fora_das_meias_estrelas_e_400(double nota)
    {
        var client = await factory.ClienteAutenticadoAsync();
        var (_, registroId) = await NaBiblioteca(client);

        var problema = await (await Put(client, registroId, "nota", new { nota })).LerJsonAsync(HttpStatusCode.BadRequest);
        Assert.True(problema.GetProperty("errors").TryGetProperty("nota", out _));
    }

    [Fact]
    public async Task Favorito_liga_e_desliga()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var (_, registroId) = await NaBiblioteca(client, "desejado");

        Assert.True((await (await Put(client, registroId, "favorito", new { favorito = true })).LerJsonAsync()).GetProperty("favorito").GetBoolean());
        Assert.False((await (await Put(client, registroId, "favorito", new { favorito = false })).LerJsonAsync()).GetProperty("favorito").GetBoolean());
    }

    [Fact]
    public async Task Onde_consumiu_fica_no_ciclo_atual_com_a_grafia_conhecida()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var (_, registroId) = await NaBiblioteca(client, tipo: "filme");

        var registro = await (await Put(client, registroId, "onde-consumiu", new { tags = new[] { "netflix", " Casa da vó ", "NETFLIX" } }))
            .LerJsonAsync();
        var ciclo = registro.GetProperty("ciclos")[0];
        Assert.Equal(["Netflix", "Casa da vó"], ciclo.GetProperty("ondeConsumiu").EnumerateArray().Select(t => t.GetString()));

        // A tag da pessoa vira sugestão no acervo em que foi usada, e só nele.
        var filmes = await (await client.GetAsync(new Uri("/v1/tags-consumo?acervo=filme", UriKind.Relative), Ct)).LerJsonAsync();
        Assert.Contains("Cinema", filmes.GetProperty("padrao").EnumerateArray().Select(t => t.GetString()));
        Assert.Equal(["Casa da vó"], filmes.GetProperty("minhas").EnumerateArray().Select(t => t.GetString()));
        var livros = await (await client.GetAsync(new Uri("/v1/tags-consumo?acervo=livro", UriKind.Relative), Ct)).LerJsonAsync();
        Assert.Empty(livros.GetProperty("minhas").EnumerateArray());

        // Em outra obra, "casa da VÓ" vira a mesma tag.
        var (_, outro) = await NaBiblioteca(client, tipo: "filme");
        registro = await (await Put(client, outro, "onde-consumiu", new { tags = new[] { "casa da VO" } })).LerJsonAsync();
        Assert.Equal("Casa da vó", registro.GetProperty("ciclos")[0].GetProperty("ondeConsumiu")[0].GetString());
    }

    [Fact]
    public async Task Onde_consumiu_acima_do_limite_e_400_e_acervo_desconhecido_tambem()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var (_, registroId) = await NaBiblioteca(client);

        await (await Put(client, registroId, "onde-consumiu", new { tags = new[] { "a", "b", "c", "d", "e", "f" } }))
            .LerJsonAsync(HttpStatusCode.BadRequest);
        await (await client.GetAsync(new Uri("/v1/tags-consumo?acervo=disco", UriKind.Relative), Ct)).LerJsonAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Termino_e_corrigido_e_recusado_antes_do_inicio()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var (_, registroId) = await NaBiblioteca(client, "em_curso", data: new { valor = "2026-03-10" });
        await client.PostAsJsonAsync(new Uri($"/v1/registros/{registroId}/transicoes", UriKind.Relative), new { para = "concluido" }, Ct);

        var registro = await (await Put(client, registroId, "termino", new { data = new { valor = "2026-04-01", precisao = "mes" } })).LerJsonAsync();
        var fim = registro.GetProperty("ciclos")[0].GetProperty("fim");
        Assert.Equal("2026-04-01", fim.GetProperty("valor").GetString());
        Assert.Equal("mes", fim.GetProperty("precisao").GetString());

        await (await Put(client, registroId, "termino", new { data = new { valor = "2026-02-01" } })).LerJsonAsync(HttpStatusCode.BadRequest);
        await (await Put(client, registroId, "termino", new { })).LerJsonAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Termino_de_obra_em_curso_e_400()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var (_, registroId) = await NaBiblioteca(client, "em_curso");
        await (await Put(client, registroId, "termino", new { data = new { valor = "2026-01-01" } })).LerJsonAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Registro_de_outra_pessoa_e_404()
    {
        var dona = await factory.ClienteAutenticadoAsync();
        var (_, registroId) = await NaBiblioteca(dona);
        var outra = await factory.ClienteAutenticadoAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await Put(outra, registroId, "nota", new { nota = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Put(outra, registroId, "favorito", new { favorito = true })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Put(outra, registroId, "onde-consumiu", new { tags = new[] { "x" } })).StatusCode);
    }

    [Fact]
    public async Task Biblioteca_filtra_por_nota_onde_consumiu_e_favoritos_e_ordena_por_nota()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var (_, cinco) = await NaBiblioteca(client);
        var (_, tres) = await NaBiblioteca(client);
        var (_, semNota) = await NaBiblioteca(client);
        await Put(client, cinco, "nota", new { nota = 5 });
        await Put(client, tres, "nota", new { nota = 3 });
        await Put(client, tres, "onde-consumiu", new { tags = new[] { "Audiolivro" } });
        await Put(client, semNota, "favorito", new { favorito = true });

        var todos = await Biblioteca(client, "ordem=nota");
        var itens = todos.GetProperty("itens").EnumerateArray().ToList();
        Assert.Equal([cinco, tres, semNota], itens.Select(i => i.GetProperty("registroId").GetString()));
        Assert.True(itens[0].GetProperty("aclamado").GetBoolean());
        Assert.Equal(["Audiolivro"], todos.GetProperty("consumos").EnumerateArray().Select(t => t.GetString()));

        Assert.Single(Titulos(await Biblioteca(client, "nota=5")));
        Assert.Equal(2, Titulos(await Biblioteca(client, "nota=3")).Count);
        Assert.Equal(Titulos(await Biblioteca(client, "consumo=Audiolivro")), [itens[1].GetProperty("obra").GetProperty("titulo").GetString()!]);
        var favoritos = await Biblioteca(client, "favoritos=true");
        Assert.Equal(semNota, favoritos.GetProperty("itens")[0].GetProperty("registroId").GetString());
        Assert.Equal(1, favoritos.GetProperty("contagem").EnumerateArray().Single(c => c.GetProperty("status").GetString() == "concluido")
            .GetProperty("total").GetInt32());

        await (await client.GetAsync(new Uri("/v1/biblioteca?nota=7", UriKind.Relative), Ct)).LerJsonAsync(HttpStatusCode.BadRequest);
    }
}
