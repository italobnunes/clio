using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Clio.Domain.Acervos;
using Clio.Domain.Obras;
using Clio.Infrastructure.Catalogo;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using static Clio.Api.IntegrationTests.Apoio;

namespace Clio.Api.IntegrationTests;

public sealed class BuscaTests(ClioApiFactory factory) : IClassFixture<ClioApiFactory>
{
    /// <summary>Palavra única (só letras): os testes da classe compartilham o banco.</summary>
    private static string Unica() =>
        new([.. Guid.NewGuid().ToString("N").Where(char.IsAsciiDigit).Take(8).Select(c => (char)('k' + (c - '0')))]);

    private static async Task<string> Cadastrar(HttpClient client, object obra)
    {
        var resposta = await client.PostAsJsonAsync(new Uri("/v1/obras", UriKind.Relative), obra, Ct);
        return (await resposta.LerJsonAsync(HttpStatusCode.Created)).GetProperty("id").GetString()!;
    }

    private static async Task<JsonElement> Buscar(HttpClient client, string termo, string? tipo = null)
    {
        var url = $"/v1/busca?q={Uri.EscapeDataString(termo)}" + (tipo is null ? "" : $"&tipo={tipo}");
        return await (await client.GetAsync(new Uri(url, UriKind.Relative), Ct)).LerJsonAsync();
    }

    private static List<string> Titulos(JsonElement busca) =>
        [.. busca.GetProperty("obras").EnumerateArray().Select(o => o.GetProperty("titulo").GetString()!)];

    [Theory]
    [InlineData("dom casmurro")]
    [InlineData("Dom Casmurro")]
    [InlineData("DÔM CASMURRÔ")]
    [InlineData("dom casmuro")] // erro de digitação
    [InlineData("casmurro")] // trecho
    public async Task Acha_a_obra_com_ou_sem_acento_caixa_e_erro_de_digitacao(string termo)
    {
        var client = await factory.ClienteAutenticadoAsync();
        var marca = Unica();
        var titulo = $"Dom Casmurro {marca}";
        await Cadastrar(client, new { tipo = "livro", titulo, ano = 1899 });

        var busca = await Buscar(client, $"{termo} {marca}");

        Assert.Contains(titulo, Titulos(busca));
    }

    [Fact]
    public async Task Acha_pelo_titulo_original_e_pelo_nome_de_quem_assina()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var marca = Unica();
        var titulo = $"A Viagem de Chihiro {marca}";
        await Cadastrar(client, new
        {
            tipo = "filme",
            titulo,
            tituloOriginal = $"Sen to Chihiro {marca}",
            creditos = new[] { new { nome = $"Hayao Miyazaki {marca}", papel = "diretor" } },
        });

        Assert.Contains(titulo, Titulos(await Buscar(client, $"sen to chihiro {marca}")));
        Assert.Contains(titulo, Titulos(await Buscar(client, $"miyazaki {marca}")));
    }

    [Fact]
    public async Task Titulo_exato_vem_antes_de_parecidos()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var marca = Unica();
        await Cadastrar(client, new { tipo = "livro", titulo = $"{marca} e o Mar" });
        await Cadastrar(client, new { tipo = "livro", titulo = $"O Velho {marca} e o Mar" });
        await Cadastrar(client, new { tipo = "livro", titulo = marca });

        var titulos = Titulos(await Buscar(client, marca));

        Assert.Equal(marca, titulos[0]);
        Assert.Equal(3, titulos.Count(t => t.Contains(marca, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Filtra_por_acervo()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var marca = Unica();
        await Cadastrar(client, new { tipo = "livro", titulo = $"Hamlet {marca}" });
        await Cadastrar(client, new { tipo = "filme", titulo = $"Hamlet {marca}", ano = 1996 });

        var busca = await Buscar(client, $"hamlet {marca}", "filme");

        var obra = Assert.Single(busca.GetProperty("obras").EnumerateArray());
        Assert.Equal("filme", obra.GetProperty("tipo").GetString());
    }

    [Fact]
    public async Task Obra_pendente_de_outra_pessoa_nao_aparece()
    {
        var ana = await factory.ClienteAutenticadoAsync("Ana");
        var bia = await factory.ClienteAutenticadoAsync("Bia");
        var marca = Unica();
        var titulo = $"Diário da Ana {marca}";
        await Cadastrar(ana, new { tipo = "livro", titulo });

        Assert.Contains(titulo, Titulos(await Buscar(ana, marca)));
        Assert.Empty(Titulos(await Buscar(bia, marca)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("a")]
    [InlineData("  ")]
    public async Task Termo_curto_nao_traz_resultados(string termo)
    {
        var client = await factory.ClienteAutenticadoAsync();

        Assert.Empty(Titulos(await Buscar(client, termo)));
    }

    [Fact]
    public async Task Acervo_desconhecido_e_recusado()
    {
        var client = await factory.ClienteAutenticadoAsync();

        var resposta = await client.GetAsync(new Uri("/v1/busca?q=dom&tipo=hq", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Termo_longo_demais_e_recusado()
    {
        var client = await factory.ClienteAutenticadoAsync();

        var resposta = await client.GetAsync(new Uri($"/v1/busca?q={new string('a', 101)}", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Sem_autenticacao_retorna_401()
    {
        var resposta = await factory.CreateClient().GetAsync(new Uri("/v1/busca?q=dom", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    // ---------- Catálogos externos ----------

    [Fact]
    public async Task Sem_fonte_externa_configurada_a_busca_e_so_local()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var marca = Unica();
        await Cadastrar(client, new { tipo = "livro", titulo = $"Odisseia {marca}" });

        var busca = await Buscar(client, $"odisseia {marca}");

        Assert.Single(Titulos(busca));
        Assert.Equal("nao_configurada", busca.GetProperty("externo").GetProperty("situacao").GetString());
    }

    [Fact]
    public async Task Fonte_externa_que_falha_nao_derruba_a_busca_local()
    {
        var client = await ClienteCom(new CatalogoFalso(falhar: true));
        var marca = Unica();
        await Cadastrar(client, new { tipo = "livro", titulo = $"Eneida {marca}" });

        var busca = await Buscar(client, $"eneida {marca}");

        Assert.Single(Titulos(busca));
        Assert.Equal("indisponivel", busca.GetProperty("externo").GetProperty("situacao").GetString());
    }

    [Fact]
    public async Task Resultado_externo_ja_gravado_nao_aparece_de_novo()
    {
        var isbnGravado = "9780306406157";
        var catalogo = new CatalogoFalso(
            new ObraExterna(FonteExterna.Isbn, isbnGravado, TipoObra.Livro, "Já no Clio", null, 1990, null),
            new ObraExterna(FonteExterna.Isbn, "9788535902778", TipoObra.Livro, "Só lá fora", null, 2001, "Fulano"));
        var client = await ClienteCom(catalogo);
        await Cadastrar(client, new { tipo = "livro", titulo = $"Livro {Unica()}", isbn = isbnGravado });

        var externo = (await Buscar(client, "qualquer")).GetProperty("externo");

        Assert.Equal("ok", externo.GetProperty("situacao").GetString());
        var obra = Assert.Single(externo.GetProperty("obras").EnumerateArray());
        Assert.Equal("Só lá fora", obra.GetProperty("titulo").GetString());
        Assert.Equal("isbn", obra.GetProperty("fonte").GetString());
    }

    /// <summary>Cliente autenticado numa variação da API com um catálogo externo falso.</summary>
    private async Task<HttpClient> ClienteCom(ICatalogoExterno catalogo)
    {
        var autenticado = await factory.ClienteAutenticadoAsync();
        var variacao = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton(catalogo)));
        var client = variacao.CreateClient();
        client.DefaultRequestHeaders.Authorization = autenticado.DefaultRequestHeaders.Authorization;
        return client;
    }

    private sealed class CatalogoFalso(params ObraExterna[] obras) : ICatalogoExterno
    {
        private readonly bool _falhar;

        public CatalogoFalso(bool falhar) : this() => _falhar = falhar;

        public FonteExterna Fonte => FonteExterna.Isbn;

        public IReadOnlySet<TipoObra> Tipos { get; } = new HashSet<TipoObra> { TipoObra.Livro };

        public Task<IReadOnlyList<ObraExterna>> BuscarAsync(string termo, TipoObra? tipo, CancellationToken ct) =>
            _falhar
                ? throw new HttpRequestException("Fonte fora do ar.")
                : Task.FromResult<IReadOnlyList<ObraExterna>>(obras);

        public Task<DetalheExterno?> ObterAsync(string idExterno, CancellationToken ct) => Task.FromResult<DetalheExterno?>(null);
    }
}
