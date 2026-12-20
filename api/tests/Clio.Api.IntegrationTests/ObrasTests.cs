using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static Clio.Api.IntegrationTests.Apoio;

namespace Clio.Api.IntegrationTests;

public sealed class ObrasTests(ClioApiFactory factory) : IClassFixture<ClioApiFactory>
{
    private static readonly Uri Obras = new("/v1/obras", UriKind.Relative);

    /// <summary>Sufixo único: os testes da classe compartilham o banco.</summary>
    private static string Unico() => Guid.NewGuid().ToString("N")[..8];

    private static Task<HttpResponseMessage> Cadastrar(HttpClient client, object obra) =>
        client.PostAsJsonAsync(Obras, obra, Ct);

    private static async Task<JsonElement> Obter(HttpClient client, string id) =>
        await (await client.GetAsync(new Uri($"/v1/obras/{id}", UriKind.Relative), Ct)).LerJsonAsync();

    private static async Task<string> ProblemaCodigo(HttpResponseMessage resposta, HttpStatusCode status)
    {
        var corpo = await resposta.LerJsonAsync(status);
        return corpo.GetProperty("codigo").GetString()!;
    }

    // ---------- Cadastro ----------

    [Fact]
    public async Task Cadastra_livro_completo_e_a_pagina_mostra_os_dados()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var titulo = $"Dom Casmurro {Unico()}";
        var isbn = IsbnAleatorio();

        var resposta = await Cadastrar(client, new
        {
            tipo = "livro",
            titulo,
            ano = 1899,
            sinopse = "Bentinho e Capitu.",
            totalPaginas = 256,
            creditos = new[] { new { nome = "Machado de Assis", papel = "autor" } },
            generos = new[] { "romance", "drama" },
            isbn = $"{isbn[..3]}-{isbn[3..]}", // com hífen: a API normaliza
        });

        var criada = await resposta.LerJsonAsync(HttpStatusCode.Created);
        Assert.Equal($"/v1/obras/{criada.GetProperty("id").GetString()}", resposta.Headers.Location?.OriginalString);

        var obra = await Obter(client, criada.GetProperty("id").GetString()!);
        Assert.Equal("livro", obra.GetProperty("tipo").GetString());
        Assert.Equal(titulo, obra.GetProperty("titulo").GetString());
        Assert.Equal(1899, obra.GetProperty("ano").GetInt32());
        Assert.Equal(256, obra.GetProperty("totalPaginas").GetInt32());
        Assert.Equal("pendente", obra.GetProperty("statusValidacao").GetString());
        Assert.True(obra.GetProperty("criadaPorMim").GetBoolean());

        var credito = Assert.Single(obra.GetProperty("creditos").EnumerateArray());
        Assert.Equal("Machado de Assis", credito.GetProperty("nome").GetString());
        Assert.Equal("autor", credito.GetProperty("papel").GetString());
        Assert.Equal(["Drama", "Romance"], obra.GetProperty("generos").EnumerateArray().Select(g => g.GetProperty("nome").GetString()));

        var idExterno = Assert.Single(obra.GetProperty("idsExternos").EnumerateArray());
        Assert.Equal("isbn", idExterno.GetProperty("fonte").GetString());
        Assert.Equal(isbn, idExterno.GetProperty("valor").GetString());
    }

    [Fact]
    public async Task Cadastra_serie_com_temporadas()
    {
        var client = await factory.ClienteAutenticadoAsync();

        var criada = await (await Cadastrar(client, new
        {
            tipo = "serie",
            titulo = $"Roma {Unico()}",
            ano = 2005,
            situacaoPublicacao = "finalizada",
            temporadas = new[] { new { numero = 2, totalEpisodios = 10 }, new { numero = 1, totalEpisodios = 12 } },
            creditos = new[] { new { nome = "Bruno Heller", papel = "criador" } },
        })).LerJsonAsync(HttpStatusCode.Created);

        Assert.Equal("finalizada", criada.GetProperty("situacaoPublicacao").GetString());
        Assert.Equal(22, criada.GetProperty("totalEpisodios").GetInt32());
        Assert.Equal([1, 2], criada.GetProperty("temporadas").EnumerateArray().Select(t => t.GetProperty("numero").GetInt32()));
    }

    [Fact]
    public async Task Obra_antes_de_cristo_e_aceita()
    {
        var client = await factory.ClienteAutenticadoAsync();

        var criada = await (await Cadastrar(client, new { tipo = "livro", titulo = $"Ilíada {Unico()}", ano = -750 }))
            .LerJsonAsync(HttpStatusCode.Created);

        Assert.Equal(-750, criada.GetProperty("ano").GetInt32());
    }

    [Fact]
    public async Task Dados_invalidos_retornam_erros_por_campo()
    {
        var client = await factory.ClienteAutenticadoAsync();

        var corpo = await (await Cadastrar(client, new { tipo = "serie", titulo = " ", ano = 0 }))
            .LerJsonAsync(HttpStatusCode.BadRequest);

        var erros = corpo.GetProperty("errors");
        foreach (var campo in new[] { "titulo", "ano", "temporadas", "situacaoPublicacao" })
        {
            Assert.True(erros.TryGetProperty(campo, out _), $"Esperava erro em {campo}");
        }
    }

    [Fact]
    public async Task Genero_desconhecido_e_papel_de_outro_acervo_sao_recusados()
    {
        var client = await factory.ClienteAutenticadoAsync();

        var corpo = await (await Cadastrar(client, new
        {
            tipo = "filme",
            titulo = $"Filme {Unico()}",
            generos = new[] { "inexistente" },
            creditos = new[] { new { nome = "Alguém", papel = "autor" } },
        })).LerJsonAsync(HttpStatusCode.BadRequest);

        Assert.True(corpo.GetProperty("errors").TryGetProperty("generos", out _));
        Assert.True(corpo.GetProperty("errors").TryGetProperty("creditos", out _));
    }

    // ---------- Duplicatas ----------

    [Fact]
    public async Task Titulo_e_ano_parecidos_pedem_confirmacao()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var titulo = $"Memórias Póstumas {Unico()}";
        await (await Cadastrar(client, new { tipo = "livro", titulo, ano = 1881 })).LerJsonAsync(HttpStatusCode.Created);

        // Mesmo título, sem acento e em outra caixa, com ano a 1 de distância.
        var semAcento = titulo.Replace("ó", "o", StringComparison.Ordinal).ToUpperInvariant();
        var conflito = await Cadastrar(client, new { tipo = "livro", titulo = semAcento, ano = 1880 });

        var corpo = await conflito.LerJsonAsync(HttpStatusCode.Conflict);
        Assert.Equal("obras_semelhantes", corpo.GetProperty("codigo").GetString());
        Assert.Equal(titulo, Assert.Single(corpo.GetProperty("obras").EnumerateArray()).GetProperty("titulo").GetString());

        var confirmada = await Cadastrar(client, new { tipo = "livro", titulo = semAcento, ano = 1880, ignorarSemelhantes = true });
        Assert.Equal(HttpStatusCode.Created, confirmada.StatusCode);
    }

    [Fact]
    public async Task Titulo_original_tambem_conta_como_semelhante()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var original = $"Sen to Chihiro {Unico()}";
        await Cadastrar(client, new { tipo = "filme", titulo = "A Viagem de Chihiro", tituloOriginal = original, ano = 2001 });

        var conflito = await Cadastrar(client, new { tipo = "filme", titulo = original, ano = 2001 });

        Assert.Equal("obras_semelhantes", await ProblemaCodigo(conflito, HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Outro_acervo_ou_ano_distante_nao_e_semelhante()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var titulo = $"Hamlet {Unico()}";
        await Cadastrar(client, new { tipo = "livro", titulo, ano = 1603 });

        Assert.Equal(HttpStatusCode.Created, (await Cadastrar(client, new { tipo = "filme", titulo, ano = 1603 })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Cadastrar(client, new { tipo = "livro", titulo, ano = 2020 })).StatusCode);
    }

    [Fact]
    public async Task Mesmo_isbn_bloqueia_mesmo_confirmando()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var isbn = IsbnAleatorio();
        await (await Cadastrar(client, new { tipo = "livro", titulo = $"Livro A {Unico()}", isbn })).LerJsonAsync(HttpStatusCode.Created);

        var conflito = await Cadastrar(client, new { tipo = "livro", titulo = $"Livro B {Unico()}", isbn, ignorarSemelhantes = true });

        var corpo = await conflito.LerJsonAsync(HttpStatusCode.Conflict);
        Assert.Equal("obra_duplicada", corpo.GetProperty("codigo").GetString());
        Assert.Single(corpo.GetProperty("obras").EnumerateArray());
    }

    // ---------- Visibilidade ----------

    [Fact]
    public async Task Obra_pendente_so_e_vista_por_quem_cadastrou()
    {
        var ana = await factory.ClienteAutenticadoAsync("Ana");
        var bia = await factory.ClienteAutenticadoAsync("Bia");
        var titulo = $"Obra da Ana {Unico()}";
        var isbn = IsbnAleatorio();
        var id = (await (await Cadastrar(ana, new { tipo = "livro", titulo, isbn })).LerJsonAsync(HttpStatusCode.Created))
            .GetProperty("id").GetString();

        Assert.Equal(HttpStatusCode.NotFound, (await bia.GetAsync(new Uri($"/v1/obras/{id}", UriKind.Relative), Ct)).StatusCode);

        // A Bia não recebe a obra da Ana como semelhante…
        Assert.Equal(HttpStatusCode.Created, (await Cadastrar(bia, new { tipo = "livro", titulo })).StatusCode);

        // …e, no ISBN repetido, o aviso não revela qual é a obra.
        var conflito = await (await Cadastrar(bia, new { tipo = "livro", titulo = $"Outro {Unico()}", isbn })).LerJsonAsync(HttpStatusCode.Conflict);
        Assert.Empty(conflito.GetProperty("obras").EnumerateArray());
    }

    [Fact]
    public async Task Mesma_pessoa_e_reaproveitada_pelo_nome()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var nome = $"Clarice Lispector {Unico()}";

        var a = await (await Cadastrar(client, new { tipo = "livro", titulo = $"A Hora da Estrela {Unico()}", creditos = new[] { new { nome, papel = "autor" } } }))
            .LerJsonAsync(HttpStatusCode.Created);
        var b = await (await Cadastrar(client, new { tipo = "livro", titulo = $"Perto do Coração {Unico()}", creditos = new[] { new { nome = nome.ToUpperInvariant(), papel = "autor" } } }))
            .LerJsonAsync(HttpStatusCode.Created);

        static string PessoaId(JsonElement obra) => obra.GetProperty("creditos")[0].GetProperty("pessoaId").GetString()!;
        Assert.Equal(PessoaId(a), PessoaId(b));
    }

    // ---------- Apoio ----------

    [Fact]
    public async Task Generos_listam_a_taxonomia()
    {
        var client = await factory.ClienteAutenticadoAsync();

        var generos = await (await client.GetAsync(new Uri("/v1/generos", UriKind.Relative), Ct)).LerJsonAsync();

        Assert.Contains(generos.EnumerateArray(), g => g.GetProperty("slug").GetString() == "mitologia");
    }

    [Fact]
    public async Task Sem_autenticacao_retorna_401()
    {
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(new Uri("/v1/generos", UriKind.Relative), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(Obras, new { tipo = "livro", titulo = "X" }, Ct)).StatusCode);
    }

    /// <summary>ISBN-13 válido e (quase certamente) único.</summary>
    private static string IsbnAleatorio()
    {
        var doze = "978" + Random.Shared.NextInt64(100_000_000, 999_999_999).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var soma = doze.Select((c, i) => (c - '0') * (i % 2 == 0 ? 1 : 3)).Sum();
        return doze + ((10 - soma % 10) % 10).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
