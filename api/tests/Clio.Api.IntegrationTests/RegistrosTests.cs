using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static Clio.Api.IntegrationTests.Apoio;

namespace Clio.Api.IntegrationTests;

public sealed class RegistrosTests(ClioApiFactory factory) : IClassFixture<ClioApiFactory>
{
    private static readonly Uri Registros = new("/v1/registros", UriKind.Relative);

    private static async Task<string> CriarObra(HttpClient client, string tipo = "livro")
    {
        var resposta = await client.PostAsJsonAsync(new Uri("/v1/obras", UriKind.Relative),
            new { tipo, titulo = $"Obra {Guid.NewGuid():N}", ignorarSemelhantes = true }, Ct);
        return (await resposta.LerJsonAsync(HttpStatusCode.Created)).GetProperty("id").GetString()!;
    }

    private static Task<HttpResponseMessage> Criar(HttpClient client, string obraId, string status, object? data = null) =>
        client.PostAsJsonAsync(Registros, new { obraId, status, data }, Ct);

    private static async Task<JsonElement> NovoRegistro(HttpClient client, string status = "desejado", object? data = null) =>
        await (await Criar(client, await CriarObra(client), status, data)).LerJsonAsync(HttpStatusCode.Created);

    private static Task<HttpResponseMessage> Transicao(HttpClient client, JsonElement registro, string para, object? data = null, string? motivo = null) =>
        client.PostAsJsonAsync(new Uri($"/v1/registros/{Id(registro)}/transicoes", UriKind.Relative), new { para, data, motivo }, Ct);

    private static string Id(JsonElement registro) => registro.GetProperty("id").GetString()!;

    private static string[] Codigos(JsonElement lista) => [.. lista.EnumerateArray().Select(s => s.GetString()!)];

    private static async Task<string> ProblemaCodigo(HttpResponseMessage resposta, HttpStatusCode status) =>
        (await resposta.LerJsonAsync(status)).GetProperty("codigo").GetString()!;

    // ---------- Entrar na biblioteca ----------

    [Fact]
    public async Task Adiciona_a_biblioteca_e_a_pagina_da_obra_encontra_o_registro()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var obraId = await CriarObra(client);

        var semRegistro = await client.GetAsync(new Uri($"/v1/obras/{obraId}/registro", UriKind.Relative), Ct);
        Assert.Equal(HttpStatusCode.NotFound, semRegistro.StatusCode);

        var resposta = await Criar(client, obraId, "desejado");
        var criado = await resposta.LerJsonAsync(HttpStatusCode.Created);
        Assert.Equal("desejado", criado.GetProperty("status").GetString());
        Assert.Equal(["em_curso", "concluido", "abandonado"], Codigos(criado.GetProperty("transicoesPermitidas")));
        Assert.False(criado.GetProperty("podeConsumirDeNovo").GetBoolean());

        var registro = await (await client.GetAsync(new Uri($"/v1/obras/{obraId}/registro", UriKind.Relative), Ct)).LerJsonAsync();
        Assert.Equal(Id(criado), Id(registro));
        var evento = Assert.Single(registro.GetProperty("eventos").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, evento.GetProperty("de").ValueKind);
        Assert.Equal("desejado", evento.GetProperty("para").GetString());
    }

    [Fact]
    public async Task A_mesma_obra_nao_entra_duas_vezes()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var obraId = await CriarObra(client);
        var primeiro = await (await Criar(client, obraId, "desejado")).LerJsonAsync(HttpStatusCode.Created);

        var segunda = await Criar(client, obraId, "em_curso");

        var problema = await segunda.LerJsonAsync(HttpStatusCode.Conflict);
        Assert.Equal("registro_existente", problema.GetProperty("codigo").GetString());
        Assert.Equal(Id(primeiro), problema.GetProperty("registroId").GetString());
    }

    [Fact]
    public async Task Obra_pendente_de_outra_pessoa_nao_pode_ser_registrada()
    {
        var autora = await factory.ClienteAutenticadoAsync();
        var outra = await factory.ClienteAutenticadoAsync("Aspásia");
        var obraId = await CriarObra(autora);

        var resposta = await Criar(outra, obraId, "desejado");

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    [Fact]
    public async Task Concluir_direto_com_data_aproximada()
    {
        var client = await factory.ClienteAutenticadoAsync();

        var registro = await NovoRegistro(client, "concluido", new { valor = "2019-08-17", precisao = "ano" });

        var ciclo = Assert.Single(registro.GetProperty("ciclos").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, ciclo.GetProperty("inicio").ValueKind);
        Assert.Equal("2019-01-01", ciclo.GetProperty("fim").GetProperty("valor").GetString());
        Assert.Equal("ano", ciclo.GetProperty("fim").GetProperty("precisao").GetString());
        Assert.Equal("concluido", ciclo.GetProperty("status").GetString());
        Assert.True(registro.GetProperty("podeConsumirDeNovo").GetBoolean());
        Assert.Empty(registro.GetProperty("transicoesPermitidas").EnumerateArray());
    }

    [Theory]
    [InlineData("em_pausa")]
    [InlineData("abandonado")]
    public async Task Nao_entra_na_biblioteca_pausado_nem_abandonado(string status)
    {
        var client = await factory.ClienteAutenticadoAsync();

        var resposta = await Criar(client, await CriarObra(client), status);

        Assert.Equal("transicao_invalida", await ProblemaCodigo(resposta, HttpStatusCode.Conflict));
    }

    [Theory]
    [InlineData("2999-01-01", "dia")]
    [InlineData("1899-12-31", "dia")]
    [InlineData("01/02/2020", "dia")]
    public async Task Datas_invalidas_dao_400(string valor, string precisao)
    {
        var client = await factory.ClienteAutenticadoAsync();

        var resposta = await Criar(client, await CriarObra(client), "concluido", new { valor, precisao });

        var problema = await resposta.LerJsonAsync(HttpStatusCode.BadRequest);
        Assert.True(problema.GetProperty("errors").TryGetProperty("data", out _));
    }

    // ---------- Transições ----------

    [Fact]
    public async Task Percorre_comecar_pausar_retomar_abandonar_retomar_e_concluir()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var registro = await NovoRegistro(client);

        foreach (var (para, motivo) in new[]
        {
            ("em_curso", (string?)null), ("em_pausa", null), ("em_curso", null),
            ("abandonado", "Perdi o fio"), ("em_curso", null), ("concluido", null),
        })
        {
            registro = await (await Transicao(client, registro, para, motivo: motivo)).LerJsonAsync();
            Assert.Equal(para, registro.GetProperty("status").GetString());
        }

        var ciclo = Assert.Single(registro.GetProperty("ciclos").EnumerateArray());
        Assert.NotEqual(JsonValueKind.Null, ciclo.GetProperty("inicio").ValueKind);
        Assert.NotEqual(JsonValueKind.Null, ciclo.GetProperty("fim").ValueKind);
        Assert.Equal(JsonValueKind.Null, ciclo.GetProperty("motivoAbandono").ValueKind);

        // Mais recente primeiro, todos no 1º ciclo.
        var eventos = registro.GetProperty("eventos").EnumerateArray().ToList();
        Assert.Equal(["concluido", "em_curso", "abandonado", "em_curso", "em_pausa", "em_curso", "desejado"],
            eventos.Select(e => e.GetProperty("para").GetString()));
        Assert.All(eventos, e => Assert.Equal(1, e.GetProperty("ciclo").GetInt32()));
    }

    [Fact]
    public async Task Abandono_guarda_o_motivo()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var registro = await NovoRegistro(client, "em_curso");

        registro = await (await Transicao(client, registro, "abandonado", motivo: "Arrastado demais")).LerJsonAsync();

        Assert.Equal("Arrastado demais", registro.GetProperty("ciclos")[0].GetProperty("motivoAbandono").GetString());
        Assert.Equal(["em_curso", "concluido"], Codigos(registro.GetProperty("transicoesPermitidas")));
    }

    [Theory]
    [InlineData("desejado", "em_pausa")]
    [InlineData("desejado", "desejado")]
    [InlineData("em_curso", "desejado")]
    [InlineData("concluido", "em_curso")]
    [InlineData("concluido", "abandonado")]
    public async Task Transicao_fora_do_diagrama_da_409(string de, string para)
    {
        var client = await factory.ClienteAutenticadoAsync();
        var registro = await NovoRegistro(client, de);

        var resposta = await Transicao(client, registro, para);

        var problema = await resposta.LerJsonAsync(HttpStatusCode.Conflict);
        Assert.Equal("transicao_invalida", problema.GetProperty("codigo").GetString());
        Assert.Equal(de, problema.GetProperty("de").GetString());
        Assert.Equal(para, problema.GetProperty("para").GetString());
    }

    [Fact]
    public async Task Termino_antes_do_inicio_da_400()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var registro = await NovoRegistro(client, "em_curso", new { valor = "2026-03-20", precisao = "dia" });

        var resposta = await Transicao(client, registro, "concluido", new { valor = "2026-03-19", precisao = "dia" });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    // ---------- Ler de novo ----------

    [Fact]
    public async Task Ler_de_novo_cria_o_segundo_ciclo_sem_perder_o_primeiro()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var registro = await NovoRegistro(client, "concluido", new { valor = "2019-05-01", precisao = "mes" });

        var resposta = await client.PostAsJsonAsync(new Uri($"/v1/registros/{Id(registro)}/ciclos", UriKind.Relative), new { }, Ct);
        registro = await resposta.LerJsonAsync(HttpStatusCode.Created);

        Assert.Equal("em_curso", registro.GetProperty("status").GetString());
        var ciclos = registro.GetProperty("ciclos").EnumerateArray().ToList();
        Assert.Equal([2, 1], ciclos.Select(c => c.GetProperty("numero").GetInt32()));
        Assert.Equal("em_curso", ciclos[0].GetProperty("status").GetString());
        Assert.Equal("concluido", ciclos[1].GetProperty("status").GetString());
        Assert.Equal("2019-05-01", ciclos[1].GetProperty("fim").GetProperty("valor").GetString());
        Assert.Equal("mes", ciclos[1].GetProperty("fim").GetProperty("precisao").GetString());

        // Concluir a releitura mantém os dois ciclos concluídos.
        registro = await (await Transicao(client, registro, "concluido")).LerJsonAsync();
        Assert.All(registro.GetProperty("ciclos").EnumerateArray(), c => Assert.Equal("concluido", c.GetProperty("status").GetString()));
        Assert.Equal(2, registro.GetProperty("eventos")[0].GetProperty("ciclo").GetInt32());
    }

    [Fact]
    public async Task Ler_de_novo_sem_concluir_da_409()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var registro = await NovoRegistro(client, "em_curso");

        var resposta = await client.PostAsJsonAsync(new Uri($"/v1/registros/{Id(registro)}/ciclos", UriKind.Relative), new { }, Ct);

        Assert.Equal("transicao_invalida", await ProblemaCodigo(resposta, HttpStatusCode.Conflict));
    }

    // ---------- Acesso e remoção ----------

    [Fact]
    public async Task Registro_de_outra_pessoa_nao_existe_para_ela()
    {
        var dona = await factory.ClienteAutenticadoAsync();
        var outra = await factory.ClienteAutenticadoAsync("Aspásia");
        var registro = await NovoRegistro(dona);

        Assert.Equal(HttpStatusCode.NotFound, (await Transicao(outra, registro, "em_curso")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outra.DeleteAsync(new Uri($"/v1/registros/{Id(registro)}", UriKind.Relative), Ct)).StatusCode);
        Assert.Equal("desejado", (await (await dona.GetAsync(
            new Uri($"/v1/obras/{registro.GetProperty("obraId").GetString()}/registro", UriKind.Relative), Ct)).LerJsonAsync())
            .GetProperty("status").GetString());
    }

    [Fact]
    public async Task Remover_tira_a_obra_da_biblioteca_e_permite_adicionar_de_novo()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var registro = await NovoRegistro(client, "em_curso");
        var obraId = registro.GetProperty("obraId").GetString()!;

        var remocao = await client.DeleteAsync(new Uri($"/v1/registros/{Id(registro)}", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.NoContent, remocao.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(new Uri($"/v1/obras/{obraId}/registro", UriKind.Relative), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Criar(client, obraId, "desejado")).StatusCode);
    }

    [Fact]
    public async Task Sem_sessao_da_401()
    {
        var resposta = await factory.CreateClient().PostAsJsonAsync(Registros, new { obraId = Guid.NewGuid(), status = "desejado" }, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    // ---------- Idempotency-Key ----------

    private static async Task<HttpResponseMessage> ComChave(HttpClient client, string chave, Uri uri, object corpo)
    {
        using var requisicao = new HttpRequestMessage(HttpMethod.Post, uri) { Content = JsonContent.Create(corpo) };
        requisicao.Headers.Add("Idempotency-Key", chave);
        return await client.SendAsync(requisicao, Ct);
    }

    [Fact]
    public async Task Mesma_chave_repete_a_resposta_sem_gravar_de_novo()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var registro = await NovoRegistro(client, "em_curso");
        var uri = new Uri($"/v1/registros/{Id(registro)}/transicoes", UriKind.Relative);
        var chave = Guid.NewGuid().ToString();

        var primeira = await ComChave(client, chave, uri, new { para = "em_pausa" });
        var segunda = await ComChave(client, chave, uri, new { para = "em_pausa" });

        Assert.Equal(HttpStatusCode.OK, segunda.StatusCode);
        Assert.Equal(await primeira.Content.ReadAsStringAsync(Ct), await segunda.Content.ReadAsStringAsync(Ct));
        Assert.True(segunda.Headers.Contains("Idempotent-Replayed"));
        Assert.False(primeira.Headers.Contains("Idempotent-Replayed"));

        var atual = await (await client.GetAsync(new Uri($"/v1/obras/{registro.GetProperty("obraId").GetString()}/registro", UriKind.Relative), Ct)).LerJsonAsync();
        Assert.Equal(2, atual.GetProperty("eventos").GetArrayLength()); // entrada + uma pausa, não duas
    }

    [Fact]
    public async Task Repetir_a_criacao_devolve_o_mesmo_201_com_location()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var obraId = await CriarObra(client);
        var chave = Guid.NewGuid().ToString();

        var primeira = await ComChave(client, chave, Registros, new { obraId, status = "desejado" });
        var segunda = await ComChave(client, chave, Registros, new { obraId, status = "desejado" });

        Assert.Equal(HttpStatusCode.Created, primeira.StatusCode);
        Assert.Equal(HttpStatusCode.Created, segunda.StatusCode);
        Assert.Equal(primeira.Headers.Location, segunda.Headers.Location);
    }

    [Fact]
    public async Task Chave_reutilizada_em_outra_requisicao_da_422()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var registro = await NovoRegistro(client, "em_curso");
        var uri = new Uri($"/v1/registros/{Id(registro)}/transicoes", UriKind.Relative);
        var chave = Guid.NewGuid().ToString();
        await ComChave(client, chave, uri, new { para = "em_pausa" });

        var outra = await ComChave(client, chave, uri, new { para = "concluido" });

        Assert.Equal("idempotency_key_reutilizada", await ProblemaCodigo(outra, HttpStatusCode.UnprocessableEntity));
    }

    [Fact]
    public async Task Chaves_sao_por_pessoa()
    {
        var uma = await factory.ClienteAutenticadoAsync();
        var outra = await factory.ClienteAutenticadoAsync("Aspásia");
        var chave = Guid.NewGuid().ToString();

        var primeira = await ComChave(uma, chave, Registros, new { obraId = await CriarObra(uma), status = "desejado" });
        var segunda = await ComChave(outra, chave, Registros, new { obraId = await CriarObra(outra), status = "desejado" });

        Assert.Equal(HttpStatusCode.Created, primeira.StatusCode);
        Assert.Equal(HttpStatusCode.Created, segunda.StatusCode);
        Assert.False(segunda.Headers.Contains("Idempotent-Replayed"));
    }

    [Fact]
    public async Task Chave_invalida_da_400()
    {
        var client = await factory.ClienteAutenticadoAsync();

        var resposta = await ComChave(client, new string('k', 101), Registros, new { obraId = await CriarObra(client), status = "desejado" });

        Assert.Equal("idempotency_key_invalida", await ProblemaCodigo(resposta, HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task Cadastro_de_obra_com_a_mesma_chave_nao_duplica()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var uri = new Uri("/v1/obras", UriKind.Relative);
        var corpo = new { tipo = "filme", titulo = $"Filme {Guid.NewGuid():N}" };
        var chave = Guid.NewGuid().ToString();

        var primeira = await (await ComChave(client, chave, uri, corpo)).LerJsonAsync(HttpStatusCode.Created);
        var segunda = await (await ComChave(client, chave, uri, corpo)).LerJsonAsync(HttpStatusCode.Created);

        Assert.Equal(primeira.GetProperty("id").GetString(), segunda.GetProperty("id").GetString());
    }
}
