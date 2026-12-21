using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Clio.Domain.Acervos;
using Clio.Domain.Obras;
using Clio.Infrastructure.Catalogo;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using static Clio.Api.IntegrationTests.Apoio;

namespace Clio.Api.IntegrationTests;

/// <summary>Importar uma obra de um resultado externo (docs/04 §6, entrega 1.10).</summary>
public sealed class ImportacaoTests(ClioApiFactory factory) : IClassFixture<ClioApiFactory>
{
    private sealed class CatalogoFalso : ICatalogoExterno
    {
        public Dictionary<string, DetalheExterno> Detalhes { get; } = [];

        public bool Falhar { get; set; }

        public int Consultas { get; private set; }

        public FonteExterna Fonte => FonteExterna.Tmdb;

        public IReadOnlySet<TipoObra> Tipos { get; } = new HashSet<TipoObra> { TipoObra.Filme, TipoObra.Serie };

        public Task<IReadOnlyList<ObraExterna>> BuscarAsync(string termo, TipoObra? tipo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ObraExterna>>([.. Detalhes.Select(d => new ObraExterna(
                Fonte, d.Key, d.Value.Dados.Tipo, d.Value.Dados.Titulo!, null, d.Value.Dados.Ano, null, d.Value.Capa))]);

        public Task<DetalheExterno?> ObterAsync(string idExterno, CancellationToken ct)
        {
            Consultas++;
            return Falhar ? throw new HttpRequestException("fora do ar") : Task.FromResult(Detalhes.GetValueOrDefault(idExterno));
        }
    }

    private readonly CatalogoFalso _catalogo = new();

    private async Task<HttpClient> Cliente(string nome = "Safo de Lesbos")
    {
        var autenticado = await factory.ClienteAutenticadoAsync(nome);
        var client = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<ICatalogoExterno>(_catalogo))).CreateClient();
        client.DefaultRequestHeaders.Authorization = autenticado.DefaultRequestHeaders.Authorization;
        return client;
    }

    private static Task<HttpResponseMessage> Importar(HttpClient client, string id, string fonte = "tmdb") =>
        client.PostAsJsonAsync(new Uri("/v1/obras/importar", UriKind.Relative), new { fonte, idExterno = id }, Ct);

    private string NovoFilme(string titulo)
    {
        var id = $"filme/{Random.Shared.Next(1, int.MaxValue)}";
        _catalogo.Detalhes[id] = new DetalheExterno(
            new NovaObra(TipoObra.Filme, titulo, $"{titulo} (original)", 1999, "Sinopse.", DuracaoMin: 136,
                Creditos: [new NovoCredito("Lana Wachowski", PapelCredito.Diretor), new NovoCredito("Keanu Reeves", PapelCredito.Elenco)],
                Generos: ["acao", "inexistente"]),
            "https://image.tmdb.org/t/p/w342/m.jpg");
        return id;
    }

    [Fact]
    public async Task Importar_cria_obra_validada_com_capa_de_origem_e_visivel_para_todos()
    {
        var client = await Cliente();
        var titulo = $"Matrix {Guid.NewGuid():N}";
        var id = NovoFilme(titulo);

        var obra = await (await Importar(client, id)).LerJsonAsync(HttpStatusCode.Created);

        Assert.Equal("validada", obra.GetProperty("statusValidacao").GetString());
        Assert.Equal(136, obra.GetProperty("duracaoMin").GetInt32());
        Assert.Equal(["acao"], obra.GetProperty("generos").EnumerateArray().Select(g => g.GetProperty("slug").GetString()));
        Assert.Equal(2, obra.GetProperty("creditos").GetArrayLength());
        Assert.Contains(obra.GetProperty("idsExternos").EnumerateArray(),
            i => i.GetProperty("fonte").GetString() == "tmdb" && i.GetProperty("valor").GetString() == id);
        var capa = obra.GetProperty("capa");
        Assert.Equal("https://image.tmdb.org/t/p/w342/m.jpg", capa.GetProperty("url").GetString());
        Assert.Equal(3, capa.GetProperty("variantes").GetArrayLength());
        Assert.False(obra.GetProperty("podeEditarCapa").GetBoolean());

        var outra = await Cliente("Aspásia de Mileto");
        var vista = await (await outra.GetAsync(new Uri($"/v1/obras/{obra.GetProperty("id").GetString()}", UriKind.Relative), Ct)).LerJsonAsync();
        Assert.Equal(titulo, vista.GetProperty("titulo").GetString());
    }

    [Fact]
    public async Task Importar_de_novo_devolve_a_mesma_obra_sem_consultar_a_fonte()
    {
        var client = await Cliente();
        var id = NovoFilme($"Matrix {Guid.NewGuid():N}");

        var primeira = await (await Importar(client, id)).LerJsonAsync(HttpStatusCode.Created);
        var consultas = _catalogo.Consultas;
        var outra = await Cliente("Aspásia de Mileto");
        var segunda = await (await Importar(outra, id)).LerJsonAsync(HttpStatusCode.OK);

        Assert.Equal(primeira.GetProperty("id").GetString(), segunda.GetProperty("id").GetString());
        Assert.Equal(consultas, _catalogo.Consultas);

        // Na busca, o resultado externo some: a obra agora é local.
        var titulo = primeira.GetProperty("titulo").GetString()!;
        var busca = await (await client.GetAsync(new Uri($"/v1/busca?q={Uri.EscapeDataString(titulo)}&tipo=filme", UriKind.Relative), Ct)).LerJsonAsync();
        Assert.Single(busca.GetProperty("obras").EnumerateArray());
        Assert.DoesNotContain(busca.GetProperty("externo").GetProperty("obras").EnumerateArray(), o => o.GetProperty("idExterno").GetString() == id);
    }

    [Fact]
    public async Task Serie_sem_temporadas_na_fonte_e_422_e_fonte_fora_do_ar_e_503()
    {
        var client = await Cliente();
        _catalogo.Detalhes["serie/1"] = new DetalheExterno(
            new NovaObra(TipoObra.Serie, "Sem temporadas", SituacaoPublicacao: SituacaoPublicacao.EmAndamento), null);

        var incompleta = await (await Importar(client, "serie/1")).LerJsonAsync((HttpStatusCode)422);
        Assert.Equal("dados_incompletos", incompleta.GetProperty("codigo").GetString());

        Assert.Equal(HttpStatusCode.NotFound, (await Importar(client, "filme/404404")).StatusCode);

        _catalogo.Falhar = true;
        var fora = await (await Importar(client, NovoFilme("Fora do ar"))).LerJsonAsync(HttpStatusCode.ServiceUnavailable);
        Assert.Equal("catalogo_indisponivel", fora.GetProperty("codigo").GetString());
    }

    [Fact]
    public async Task Fonte_sem_adaptador_configurado_e_503()
    {
        var client = await Cliente();

        var resposta = await (await Importar(client, "OL27448W", "open_library")).LerJsonAsync(HttpStatusCode.ServiceUnavailable);

        Assert.Equal("catalogo_indisponivel", resposta.GetProperty("codigo").GetString());
    }

    [Fact]
    public async Task Busca_traz_a_capa_dos_resultados_externos()
    {
        var client = await Cliente();
        var titulo = $"Externo {Guid.NewGuid():N}";
        var id = NovoFilme(titulo);

        var busca = await (await client.GetAsync(new Uri($"/v1/busca?q={Uri.EscapeDataString(titulo)}&tipo=filme", UriKind.Relative), Ct)).LerJsonAsync();

        var externa = busca.GetProperty("externo").GetProperty("obras").EnumerateArray().Single(o => o.GetProperty("idExterno").GetString() == id);
        Assert.Equal("https://image.tmdb.org/t/p/w342/m.jpg", externa.GetProperty("capa").GetProperty("url").GetString());
        Assert.Equal(JsonValueKind.Null, externa.GetProperty("creditoPrincipal").ValueKind);
    }
}
