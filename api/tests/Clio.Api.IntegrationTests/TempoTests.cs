using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Clio.Infrastructure;
using static Clio.Api.IntegrationTests.Apoio;

namespace Clio.Api.IntegrationTests;

/// <summary>Pergaminho do Tempo, Clepsidra mínima e metas anuais (entrega 1.11).</summary>
public sealed class TempoTests(ClioApiFactory factory) : IClassFixture<ClioApiFactory>
{
    private static async Task<string> NaBiblioteca(HttpClient client, string titulo, string status, object? data = null, string tipo = "livro")
    {
        object corpoObra = tipo == "livro"
            ? new { tipo, titulo, totalPaginas = 300, ignorarSemelhantes = true }
            : new { tipo, titulo, duracaoMin = 120, ignorarSemelhantes = true };
        var obra = await (await client.PostAsJsonAsync(new Uri("/v1/obras", UriKind.Relative), corpoObra, Ct)).LerJsonAsync(HttpStatusCode.Created);
        var registro = await (await client.PostAsJsonAsync(new Uri("/v1/registros", UriKind.Relative),
            new { obraId = obra.GetProperty("id").GetString(), status, data }, Ct)).LerJsonAsync(HttpStatusCode.Created);
        return registro.GetProperty("id").GetString()!;
    }

    private static async Task Reler(HttpClient client, string registroId, string inicio, object fim)
    {
        await (await client.PostAsJsonAsync(new Uri($"/v1/registros/{registroId}/ciclos", UriKind.Relative),
            new { data = new { valor = inicio } }, Ct)).LerJsonAsync(HttpStatusCode.Created);
        await (await client.PostAsJsonAsync(new Uri($"/v1/registros/{registroId}/transicoes", UriKind.Relative),
            new { para = "concluido", data = fim }, Ct)).LerJsonAsync();
    }

    private static async Task<JsonElement> Get(HttpClient client, string url, HttpStatusCode esperado = HttpStatusCode.OK) =>
        await (await client.GetAsync(new Uri(url, UriKind.Relative), Ct)).LerJsonAsync(esperado);

    private static List<string> Titulos(JsonElement pergaminho) =>
        [.. pergaminho.GetProperty("entradas").EnumerateArray().Select(e => e.GetProperty("obra").GetProperty("titulo").GetString()!)];

    private static Task<HttpResponseMessage> PutMeta(HttpClient client, object ano, string acervo, int alvo) =>
        client.PutAsJsonAsync(new Uri($"/v1/metas/{ano}/{acervo}", UriKind.Relative), new { alvo }, Ct);

    /// <summary>Uma pessoa com: Odisseia lida em 2019 e relida em março de 2020, Eneida em "março de 2020",
    /// Ben-Hur em "2020" e Ilíada em curso.</summary>
    private async Task<HttpClient> ComHistorico()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var odisseia = await NaBiblioteca(client, "Odisseia", "concluido", new { valor = "2019-08-17" });
        await Reler(client, odisseia, "2020-02-01", new { valor = "2020-03-10" });
        await NaBiblioteca(client, "Eneida", "concluido", new { valor = "2020-03-20", precisao = "mes" });
        await NaBiblioteca(client, "Ben-Hur", "concluido", new { valor = "2020-06-01", precisao = "ano" }, "filme");
        await NaBiblioteca(client, "Ilíada", "em_curso");
        return client;
    }

    [Fact]
    public async Task Pergaminho_traz_os_ciclos_concluidos_do_ano_com_releituras_e_datas_aproximadas_no_fim()
    {
        var client = await ComHistorico();

        var ano2020 = await Get(client, "/v1/pergaminho?ano=2020");

        Assert.Equal(2020, ano2020.GetProperty("ano").GetInt32());
        Assert.Equal([2020, 2019], ano2020.GetProperty("anos").EnumerateArray().Select(a => a.GetInt32()));
        // Dia antes de "algum dia de março", que vem antes de "em algum momento de 2020".
        Assert.Equal(["Odisseia", "Eneida", "Ben-Hur"], Titulos(ano2020));

        var releitura = ano2020.GetProperty("entradas")[0];
        Assert.True(releitura.GetProperty("releitura").GetBoolean());
        Assert.Equal(2, releitura.GetProperty("ciclo").GetInt32());
        Assert.Equal("2020-03-10", releitura.GetProperty("data").GetProperty("valor").GetString());
        Assert.False(releitura.GetProperty("emDia").GetBoolean());
        var aproximada = ano2020.GetProperty("entradas")[2].GetProperty("data");
        Assert.Equal(("2020-01-01", "ano"), (aproximada.GetProperty("valor").GetString(), aproximada.GetProperty("precisao").GetString()));

        var ano2019 = await Get(client, "/v1/pergaminho?ano=2019");
        var primeira = Assert.Single(ano2019.GetProperty("entradas").EnumerateArray());
        Assert.False(primeira.GetProperty("releitura").GetBoolean());
        Assert.Equal(1, primeira.GetProperty("ciclo").GetInt32());
    }

    [Fact]
    public async Task Releitura_no_mesmo_dia_vem_antes_da_primeira_leitura()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var registro = await NaBiblioteca(client, "Medeia", "concluido", new { valor = "2021-05-02" });
        await Reler(client, registro, "2021-05-02", new { valor = "2021-05-02" });

        var ano = await Get(client, "/v1/pergaminho?ano=2021");

        Assert.Equal([2, 1], ano.GetProperty("entradas").EnumerateArray().Select(e => e.GetProperty("ciclo").GetInt32()));
    }

    [Fact]
    public async Task Pergaminho_filtra_por_acervo_e_sem_ano_abre_o_mais_recente_com_conclusoes()
    {
        var client = await ComHistorico();

        var filmes = await Get(client, "/v1/pergaminho?acervo=filme");
        Assert.Equal(2020, filmes.GetProperty("ano").GetInt32());
        Assert.Equal(["Ben-Hur"], Titulos(filmes));
        Assert.Equal([2020], filmes.GetProperty("anos").EnumerateArray().Select(a => a.GetInt32()));

        var series = await Get(client, "/v1/pergaminho?acervo=serie");
        Assert.Empty(series.GetProperty("entradas").EnumerateArray());
        Assert.Empty(series.GetProperty("anos").EnumerateArray());

        var outra = await factory.ClienteAutenticadoAsync("Aspásia de Mileto");
        Assert.Empty((await Get(outra, "/v1/pergaminho?ano=2020")).GetProperty("entradas").EnumerateArray());
    }

    [Theory]
    [InlineData("/v1/pergaminho?acervo=hq", "acervo")]
    [InlineData("/v1/pergaminho?ano=1899", "ano")]
    [InlineData("/v1/clepsidra?ano=10000", "ano")]
    public async Task Filtros_invalidos_dao_400(string url, string campo)
    {
        var client = await factory.ClienteAutenticadoAsync();

        var problema = await Get(client, url, HttpStatusCode.BadRequest);

        Assert.True(problema.GetProperty("errors").TryGetProperty(campo, out _));
    }

    [Fact]
    public async Task Clepsidra_conta_ciclos_concluidos_por_acervo_e_releituras_contam_de_novo()
    {
        var client = await ComHistorico();

        var ano2020 = await Get(client, "/v1/clepsidra?ano=2020");

        Assert.Equal(["livro", "filme", "serie"], ano2020.GetProperty("acervos").EnumerateArray().Select(a => a.GetProperty("acervo").GetString()));
        Assert.Equal([2, 1, 0], ano2020.GetProperty("acervos").EnumerateArray().Select(a => a.GetProperty("concluidos").GetInt32()));
        Assert.All(ano2020.GetProperty("acervos").EnumerateArray(), a => Assert.Equal(JsonValueKind.Null, a.GetProperty("meta").ValueKind));
        Assert.Equal(1, (await Get(client, "/v1/clepsidra?ano=2019")).GetProperty("acervos")[0].GetProperty("concluidos").GetInt32());
    }

    [Fact]
    public async Task Meta_do_ano_atual_mostra_o_progresso_e_pode_mudar_e_sair()
    {
        var client = await factory.ClienteAutenticadoAsync();
        await NaBiblioteca(client, "Concluído hoje", "concluido");
        var atual = (await Get(client, "/v1/clepsidra")).GetProperty("anoAtual").GetInt32();

        var clepsidra = await (await PutMeta(client, atual, "livro", 24)).LerJsonAsync();
        var livros = clepsidra.GetProperty("acervos")[0];
        Assert.Equal((atual, 24, 1), (clepsidra.GetProperty("ano").GetInt32(), livros.GetProperty("meta").GetInt32(), livros.GetProperty("concluidos").GetInt32()));

        clepsidra = await (await PutMeta(client, atual, "livro", 30)).LerJsonAsync();
        Assert.Equal(30, clepsidra.GetProperty("acervos")[0].GetProperty("meta").GetInt32());

        // O próximo ano já aceita meta, sem mexer na deste.
        await (await PutMeta(client, atual + 1, "filme", 50)).LerJsonAsync();
        Assert.Equal(JsonValueKind.Null, (await Get(client, "/v1/clepsidra")).GetProperty("acervos")[1].GetProperty("meta").ValueKind);

        clepsidra = await (await client.DeleteAsync(new Uri($"/v1/metas/{atual}/livro", UriKind.Relative), Ct)).LerJsonAsync();
        Assert.Equal(JsonValueKind.Null, clepsidra.GetProperty("acervos")[0].GetProperty("meta").ValueKind);
    }

    [Fact]
    public async Task Meta_fora_dos_limites_e_400()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var atual = (await Get(client, "/v1/clepsidra")).GetProperty("anoAtual").GetInt32();

        async Task Campo(HttpResponseMessage resposta, string campo) =>
            Assert.True((await resposta.LerJsonAsync(HttpStatusCode.BadRequest)).GetProperty("errors").TryGetProperty(campo, out _));

        await Campo(await PutMeta(client, atual - 1, "livro", 10), "ano");
        await Campo(await PutMeta(client, atual + 2, "livro", 10), "ano");
        await Campo(await PutMeta(client, atual, "livro", 0), "alvo");
        await Campo(await PutMeta(client, atual, "livro", 1001), "alvo");
        await Campo(await PutMeta(client, atual, "hq", 10), "acervo");
        await Campo(await client.DeleteAsync(new Uri($"/v1/metas/{atual - 1}/livro", UriKind.Relative), Ct), "ano");
    }

    [Theory]
    [InlineData("America/Sao_Paulo", "2025-12-31")] // 23h da véspera em Brasília
    [InlineData("Asia/Tokyo", "2026-01-01")]
    [InlineData("Fuso/Inexistente", "2025-12-31")] // cai no padrão (São Paulo)
    [InlineData(null, "2025-12-31")]
    public void Hoje_e_o_dia_no_fuso_da_pessoa(string? fuso, string esperado)
    {
        var agora = new DateTimeOffset(2026, 1, 1, 2, 0, 0, TimeSpan.Zero);

        Assert.Equal(DateOnly.Parse(esperado, System.Globalization.CultureInfo.InvariantCulture), Calendario.Hoje(fuso, agora));
    }
}
