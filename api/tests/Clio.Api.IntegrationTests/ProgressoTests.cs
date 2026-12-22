using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Clio.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Clio.Api.IntegrationTests.Apoio;

namespace Clio.Api.IntegrationTests;

public sealed class ProgressoTests(ClioApiFactory factory) : IClassFixture<ClioApiFactory>
{
    private static async Task<string> CriarObra(HttpClient client, object obra)
    {
        var resposta = await client.PostAsJsonAsync(new Uri("/v1/obras", UriKind.Relative), obra, Ct);
        return (await resposta.LerJsonAsync(HttpStatusCode.Created)).GetProperty("id").GetString()!;
    }

    private static Task<string> Livro(HttpClient client, int? paginas = 200) =>
        CriarObra(client, new { tipo = "livro", titulo = $"Livro {Guid.NewGuid():N}", totalPaginas = paginas, ignorarSemelhantes = true });

    private static Task<string> Serie(HttpClient client, string situacao, params int[] episodios) =>
        CriarObra(client, new
        {
            tipo = "serie",
            titulo = $"Série {Guid.NewGuid():N}",
            situacaoPublicacao = situacao,
            temporadas = episodios.Select((total, i) => new { numero = i + 1, totalEpisodios = total }).ToArray(),
            ignorarSemelhantes = true,
        });

    private static async Task<JsonElement> Registrar(HttpClient client, string obraId, string status = "desejado") =>
        await (await client.PostAsJsonAsync(new Uri("/v1/registros", UriKind.Relative), new { obraId, status }, Ct))
            .LerJsonAsync(HttpStatusCode.Created);

    private static Task<HttpResponseMessage> Progresso(HttpClient client, JsonElement registro, int valor, string? modo = null, int? totalPaginas = null) =>
        client.PostAsJsonAsync(new Uri($"/v1/registros/{registro.GetProperty("id").GetString()}/progresso", UriKind.Relative),
            new { valor, modo, totalPaginas }, Ct);

    private static async Task<JsonElement> Andar(HttpClient client, JsonElement registro, int valor, string? modo = null, int? totalPaginas = null) =>
        await (await Progresso(client, registro, valor, modo, totalPaginas)).LerJsonAsync();

    private static JsonElement P(JsonElement registro) => registro.GetProperty("progresso");

    // ---------- Livro ----------

    [Fact]
    public async Task Ler_um_livro_de_ponta_a_ponta_gera_historico_correto()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var registro = await Registrar(client, await Livro(client, 200));
        Assert.Equal("paginas", P(registro).GetProperty("modo").GetString());
        Assert.Equal(200, P(registro).GetProperty("total").GetInt32());

        foreach (var pagina in new[] { 30, 75, 140, 200 })
        {
            registro = await Andar(client, registro, pagina);
        }

        Assert.Equal("em_curso", registro.GetProperty("status").GetString());
        Assert.Equal(200, P(registro).GetProperty("valor").GetInt32());
        Assert.True(P(registro).GetProperty("chegouAoFim").GetBoolean());
        var ritmo = registro.GetProperty("ritmo").EnumerateArray().ToList();
        Assert.Equal([30, 75, 140, 200], ritmo.Select(p => p.GetProperty("valor").GetInt32()));
        Assert.Equal([30, 45, 65, 60], ritmo.Select(p => p.GetProperty("delta").GetInt32()));
        Assert.Equal(200, ritmo.Sum(p => p.GetProperty("delta").GetInt32()));

        // Chegar ao fim oferece a conclusão, mas quem conclui é a pessoa.
        registro = await (await client.PostAsJsonAsync(
            new Uri($"/v1/registros/{registro.GetProperty("id").GetString()}/transicoes", UriKind.Relative), new { para = "concluido" }, Ct)).LerJsonAsync();
        Assert.False(P(registro).GetProperty("podeAtualizar").GetBoolean());
        Assert.False(P(registro).GetProperty("chegouAoFim").GetBoolean());
    }

    [Fact]
    public async Task Atualizar_um_desejado_o_poe_em_curso()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var registro = await Registrar(client, await Livro(client));

        registro = await Andar(client, registro, 12);

        Assert.Equal("em_curso", registro.GetProperty("status").GetString());
        Assert.Equal("em_curso", registro.GetProperty("eventos")[0].GetProperty("para").GetString());
        Assert.NotEqual(JsonValueKind.Null, registro.GetProperty("ciclos")[0].GetProperty("inicio").ValueKind);
    }

    [Fact]
    public async Task Total_da_edicao_e_editavel_e_percentual_conta_paginas()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var registro = await Registrar(client, await Livro(client, 200), "em_curso");

        registro = await Andar(client, registro, 250, totalPaginas: 400);
        Assert.Equal(400, P(registro).GetProperty("total").GetInt32());
        Assert.Equal(400, P(registro).GetProperty("totalPaginasEdicao").GetInt32());

        registro = await Andar(client, registro, 75, "percentual"); // 75% de 400 = 300 páginas
        Assert.Equal("percentual", P(registro).GetProperty("modo").GetString());
        Assert.Equal(100, P(registro).GetProperty("total").GetInt32());
        Assert.Equal(50, registro.GetProperty("ritmo")[1].GetProperty("delta").GetInt32());
        Assert.Equal(["paginas", "percentual", "minutos"],
            P(registro).GetProperty("modosDisponiveis").EnumerateArray().Select(m => m.GetString()));
    }

    [Theory]
    [InlineData(201, null)]
    [InlineData(-1, null)]
    [InlineData(10, "episodios")]
    public async Task Valores_fora_do_permitido_dao_400(int valor, string? modo)
    {
        var client = await factory.ClienteAutenticadoAsync();
        var registro = await Registrar(client, await Livro(client, 200), "em_curso");

        var resposta = await Progresso(client, registro, valor, modo);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Concluido_nao_recebe_progresso()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var registro = await Registrar(client, await Livro(client), "concluido");

        var resposta = await Progresso(client, registro, 10);

        Assert.Equal("transicao_invalida", (await resposta.LerJsonAsync(HttpStatusCode.Conflict)).GetProperty("codigo").GetString());
    }

    // ---------- Série ----------

    [Fact]
    public async Task Assistir_serie_episodio_a_episodio_ate_ficar_em_dia()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var registro = await Registrar(client, await Serie(client, "em_andamento", 3, 2));
        Assert.Equal("episodios", P(registro).GetProperty("modo").GetString());
        Assert.Equal(5, P(registro).GetProperty("total").GetInt32());
        Assert.Equal(JsonValueKind.Null, P(registro).GetProperty("ultimo").ValueKind);
        Assert.Equal(1, P(registro).GetProperty("proximo").GetProperty("episodio").GetInt32());

        for (var e = 1; e <= 5; e++)
        {
            registro = await Andar(client, registro, e);
        }

        // T1 tem 3 episódios: o 4º absoluto é T2E1, o 5º é T2E2.
        Assert.Equal(2, P(registro).GetProperty("ultimo").GetProperty("temporada").GetInt32());
        Assert.Equal(2, P(registro).GetProperty("ultimo").GetProperty("episodio").GetInt32());
        Assert.Equal(JsonValueKind.Null, P(registro).GetProperty("proximo").ValueKind);
        Assert.True(P(registro).GetProperty("chegouAoFim").GetBoolean());
        Assert.All(registro.GetProperty("ritmo").EnumerateArray(), p => Assert.Equal(1, p.GetProperty("delta").GetInt32()));

        registro = await (await client.PostAsJsonAsync(
            new Uri($"/v1/registros/{registro.GetProperty("id").GetString()}/transicoes", UriKind.Relative), new { para = "concluido" }, Ct)).LerJsonAsync();

        Assert.Equal("concluido", registro.GetProperty("status").GetString());
        Assert.True(P(registro).GetProperty("emDia").GetBoolean());
        Assert.NotEqual(JsonValueKind.Null, P(registro).GetProperty("emDiaDesde").ValueKind);
        Assert.False(P(registro).GetProperty("novidadeDisponivel").GetBoolean());
    }

    [Fact]
    public async Task Temporada_inteira_de_uma_vez()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var registro = await Registrar(client, await Serie(client, "finalizada", 8, 10), "em_curso");

        registro = await Andar(client, registro, 8);

        Assert.Equal(8, registro.GetProperty("ritmo")[0].GetProperty("delta").GetInt32());
        Assert.Equal(2, P(registro).GetProperty("proximo").GetProperty("temporada").GetInt32());
        Assert.Equal(1, P(registro).GetProperty("proximo").GetProperty("episodio").GetInt32());
    }

    [Fact]
    public async Task Serie_finalizada_concluida_nao_fica_em_dia()
    {
        var client = await factory.ClienteAutenticadoAsync();

        var registro = await Registrar(client, await Serie(client, "finalizada", 6), "concluido");

        Assert.False(P(registro).GetProperty("emDia").GetBoolean());
    }

    // ---------- Filme ----------

    [Fact]
    public async Task Filme_marca_o_minuto_em_que_parou()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var obraId = await CriarObra(client, new { tipo = "filme", titulo = $"Filme {Guid.NewGuid():N}", duracaoMin = 113, ignorarSemelhantes = true });
        var registro = await Registrar(client, obraId, "em_curso");

        registro = await Andar(client, registro, 47);

        Assert.Equal("minutos", P(registro).GetProperty("modo").GetString());
        Assert.Equal(113, P(registro).GetProperty("total").GetInt32());
        Assert.Equal(47, P(registro).GetProperty("valor").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, (await Progresso(client, registro, 114)).StatusCode);
    }

    // ---------- Acesso e idempotência ----------

    [Fact]
    public async Task Progresso_de_registro_alheio_da_404()
    {
        var dona = await factory.ClienteAutenticadoAsync();
        var outra = await factory.ClienteAutenticadoAsync("Aspásia");
        var registro = await Registrar(dona, await Livro(dona), "em_curso");

        Assert.Equal(HttpStatusCode.NotFound, (await Progresso(outra, registro, 10)).StatusCode);
    }

    [Fact]
    public async Task Mesma_chave_nao_duplica_o_historico()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var registro = await Registrar(client, await Livro(client), "em_curso");
        var uri = new Uri($"/v1/registros/{registro.GetProperty("id").GetString()}/progresso", UriKind.Relative);
        var chave = Guid.NewGuid().ToString();

        for (var i = 0; i < 2; i++)
        {
            using var requisicao = new HttpRequestMessage(HttpMethod.Post, uri) { Content = JsonContent.Create(new { valor = 50 }) };
            requisicao.Headers.Add("Idempotency-Key", chave);
            Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(requisicao, Ct)).StatusCode);
        }

        var atual = await (await client.GetAsync(
            new Uri($"/v1/obras/{registro.GetProperty("obraId").GetString()}/registro", UriKind.Relative), Ct)).LerJsonAsync();
        Assert.Single(atual.GetProperty("ritmo").EnumerateArray());
    }

    // ---------- Fila offline (1.14) ----------

    [Fact]
    public async Task Progresso_da_fila_offline_nao_desfaz_mudanca_mais_nova()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var registro = await Registrar(client, await Livro(client), "em_curso");
        var uri = new Uri($"/v1/registros/{registro.GetProperty("id").GetString()}/progresso", UriKind.Relative);
        var antesDeTudo = DateTimeOffset.UtcNow.AddMinutes(-10);

        // Feita offline há 10 minutos, mas o registro mudou depois (foi criado agora): recusada.
        var antiga = await client.PostAsJsonAsync(uri, new { valor = 20, registradoEm = antesDeTudo }, Ct);
        Assert.Equal(HttpStatusCode.Conflict, antiga.StatusCode);
        Assert.Equal("registro_desatualizado", (await antiga.LerJsonAsync(HttpStatusCode.Conflict)).GetProperty("codigo").GetString());

        // Feita depois da última mudança: aplicada.
        var nova = await (await client.PostAsJsonAsync(uri, new { valor = 40, registradoEm = DateTimeOffset.UtcNow.AddSeconds(5) }, Ct)).LerJsonAsync();
        Assert.Equal(40, P(nova).GetProperty("valor").GetInt32());

        // Sem registradoEm (online), nada muda no comportamento.
        Assert.Equal(60, P(await Andar(client, nova, 60)).GetProperty("valor").GetInt32());
    }

    [Fact]
    public async Task Chave_reenviada_dias_depois_ainda_nao_duplica()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var registro = await Registrar(client, await Livro(client), "em_curso");
        var uri = new Uri($"/v1/registros/{registro.GetProperty("id").GetString()}/progresso", UriKind.Relative);
        var chave = Guid.NewGuid().ToString();

        async Task<HttpStatusCode> Enviar()
        {
            using var requisicao = new HttpRequestMessage(HttpMethod.Post, uri) { Content = JsonContent.Create(new { valor = 50 }) };
            requisicao.Headers.Add("Idempotency-Key", chave);
            return (await client.SendAsync(requisicao, Ct)).StatusCode;
        }

        Assert.Equal(HttpStatusCode.OK, await Enviar());
        await using (var escopo = factory.Services.CreateAsyncScope())
        {
            var db = escopo.ServiceProvider.GetRequiredService<ClioDbContext>();
            await db.Database.ExecuteSqlAsync($"update chaves_idempotencia set criada_em = now() - interval '3 days' where chave = {chave}", Ct);
        }

        Assert.Equal(HttpStatusCode.OK, await Enviar());
        var atual = await (await client.GetAsync(
            new Uri($"/v1/obras/{registro.GetProperty("obraId").GetString()}/registro", UriKind.Relative), Ct)).LerJsonAsync();
        Assert.Single(atual.GetProperty("ritmo").EnumerateArray());
    }
}
