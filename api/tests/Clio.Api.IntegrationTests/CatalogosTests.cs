using System.Net;
using System.Text;
using Clio.Domain.Acervos;
using Clio.Domain.Obras;
using Clio.Infrastructure.Catalogo;
using Clio.Infrastructure.Imagens;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using static Clio.Api.IntegrationTests.Apoio;

namespace Clio.Api.IntegrationTests;

/// <summary>
/// Adaptadores do TMDB e da Open Library contra respostas no formato das APIs (docs/10 §3.5),
/// sem sair para a internet.
/// </summary>
public sealed class CatalogosTests
{
    /// <summary>Responde pelo caminho e pela consulta pedidos; o resto é 404. Guarda o que foi pedido.</summary>
    private sealed class HttpGravado(Dictionary<string, string> respostas) : HttpMessageHandler
    {
        public List<string> Pedidos { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var caminho = request.RequestUri!.PathAndQuery;
            Pedidos.Add(caminho);
            var json = respostas.FirstOrDefault(r => caminho.StartsWith(r.Key, StringComparison.Ordinal)).Value;
            return Task.FromResult(json is null
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
        }
    }

    private static readonly IOptions<OpcoesCatalogos> Opcoes = Options.Create(new OpcoesCatalogos());

    /// <summary>Relógio parado em 21/12/2026, para as datas dos lançamentos.</summary>
    private sealed class RelogioFixo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);
    }

    private static (CatalogoTmdb, HttpGravado) Tmdb(Dictionary<string, string> respostas)
    {
        var http = new HttpGravado(respostas);
        return (new CatalogoTmdb(new HttpClient(http) { BaseAddress = new Uri("https://api.themoviedb.org/3/") }, Opcoes,
            new MemoryCache(new MemoryCacheOptions()), new RelogioFixo()), http);
    }

    private static (CatalogoOpenLibrary, HttpGravado) OpenLibrary(Dictionary<string, string> respostas)
    {
        var http = new HttpGravado(respostas);
        return (new CatalogoOpenLibrary(new HttpClient(http) { BaseAddress = new Uri("https://openlibrary.org/") }, Opcoes,
            new MemoryCache(new MemoryCacheOptions())), http);
    }

    [Fact]
    public async Task Tmdb_busca_filmes_e_series_com_id_por_acervo_e_guarda_em_cache()
    {
        var (tmdb, http) = Tmdb(new()
        {
            ["/3/search/movie"] = """
                {"page":1,"results":[
                  {"id":603,"title":"Matrix","original_title":"The Matrix","release_date":"1999-03-31","poster_path":"/m.jpg"},
                  {"id":1,"title":"","original_title":"","release_date":"","poster_path":null}]}
                """,
            ["/3/search/tv"] = """
                {"page":1,"results":[{"id":1399,"name":"Game of Thrones","original_name":"Game of Thrones","first_air_date":"2011-04-17","poster_path":null}]}
                """,
        });

        var obras = await tmdb.BuscarAsync("matrix", null, Ct);

        Assert.Equal(["filme/603", "serie/1399"], obras.Select(o => o.IdExterno));
        var filme = obras[0];
        Assert.Equal((TipoObra.Filme, "Matrix", "The Matrix", 1999), (filme.Tipo, filme.Titulo, filme.TituloOriginal, filme.Ano));
        Assert.Equal("https://image.tmdb.org/t/p/w342/m.jpg", filme.Capa);
        Assert.Null(obras[1].Capa);
        Assert.Contains(http.Pedidos, p => p.Contains("language=pt-BR", StringComparison.Ordinal));

        await tmdb.BuscarAsync("matrix", null, Ct);
        Assert.Equal(2, http.Pedidos.Count);

        await tmdb.BuscarAsync("matrix", TipoObra.Serie, Ct);
        Assert.Equal("/3/search/tv", http.Pedidos[^1].Split('?')[0]);
    }

    [Fact]
    public async Task Tmdb_lancamentos_dos_ultimos_60_dias_sem_os_sem_poster_e_em_cache()
    {
        var (tmdb, http) = Tmdb(new()
        {
            ["/3/discover/movie"] = """
                {"page":1,"results":[
                  {"id":10,"title":"Estreia","original_title":"Premiere","release_date":"2026-12-10","poster_path":"/e.jpg"},
                  {"id":11,"title":"Sem pôster","original_title":"No poster","release_date":"2026-12-01","poster_path":null}]}
                """,
            ["/3/discover/tv"] = """
                {"page":1,"results":[{"id":20,"name":"Série nova","original_name":"New show","first_air_date":"2026-11-02","poster_path":"/s.jpg"}]}
                """,
        });

        var filmes = await tmdb.LancamentosAsync(TipoObra.Filme, Ct);
        var series = await tmdb.LancamentosAsync(TipoObra.Serie, Ct);

        Assert.Equal(["filme/10"], filmes.Select(o => o.IdExterno));
        Assert.Equal(["serie/20"], series.Select(o => o.IdExterno));
        Assert.Contains("release_date.gte=2026-10-22", http.Pedidos[0], StringComparison.Ordinal);
        Assert.Contains("release_date.lte=2026-12-21", http.Pedidos[0], StringComparison.Ordinal);
        Assert.Contains("region=BR", http.Pedidos[0], StringComparison.Ordinal);
        Assert.Contains("primary_release_date.gte=2026-04-25", http.Pedidos[0], StringComparison.Ordinal);
        Assert.Contains("first_air_date.gte=2026-10-22", http.Pedidos[1], StringComparison.Ordinal);

        await tmdb.LancamentosAsync(TipoObra.Filme, Ct);
        Assert.Equal(2, http.Pedidos.Count);
        Assert.Empty(await tmdb.LancamentosAsync(TipoObra.Livro, Ct));
    }

    [Fact]
    public async Task Tmdb_detalhe_de_filme_traz_direcao_roteiro_elenco_duracao_e_generos()
    {
        var (tmdb, _) = Tmdb(new()
        {
            ["/3/movie/603"] = """
                {"id":603,"title":"Matrix","original_title":"The Matrix","release_date":"1999-03-31","overview":"Um hacker descobre a verdade.",
                 "runtime":136,"poster_path":"/m.jpg","genres":[{"id":28,"name":"Ação"},{"id":878,"name":"Ficção científica"},{"id":10770,"name":"Cinema TV"}],
                 "credits":{
                   "cast":[{"name":"Keanu Reeves","order":0},{"name":"Laurence Fishburne","order":1},{"name":"Carrie-Anne Moss","order":2},
                           {"name":"Hugo Weaving","order":3},{"name":"Joe Pantoliano","order":4},{"name":"Marcus Chong","order":5}],
                   "crew":[{"name":"Lana Wachowski","job":"Director"},{"name":"Lilly Wachowski","job":"Director"},
                           {"name":"Lana Wachowski","job":"Writer"},{"name":"Bill Pope","job":"Director of Photography"}]}}
                """,
        });

        var detalhe = await tmdb.ObterAsync("filme/603", Ct);

        var d = detalhe!.Dados;
        Assert.Equal((TipoObra.Filme, "Matrix", "The Matrix", 1999, 136), (d.Tipo, d.Titulo, d.TituloOriginal, d.Ano, d.DuracaoMin));
        Assert.Equal(["acao", "ficcao-cientifica"], d.Generos);
        Assert.Equal(2, d.CreditosOuVazio.Count(c => c.Papel == PapelCredito.Diretor));
        Assert.Equal(["Lana Wachowski"], d.CreditosOuVazio.Where(c => c.Papel == PapelCredito.Roteirista).Select(c => c.Nome));
        Assert.Equal(5, d.CreditosOuVazio.Count(c => c.Papel == PapelCredito.Elenco));
        Assert.Empty(ValidacaoObra.Validar(d, 2026));
        Assert.Equal("https://image.tmdb.org/t/p/w342/m.jpg", detalhe.Capa);
    }

    [Fact]
    public async Task Tmdb_detalhe_de_serie_traz_temporadas_sem_especiais_e_situacao()
    {
        var (tmdb, _) = Tmdb(new()
        {
            ["/3/tv/1399"] = """
                {"id":1399,"name":"A Guerra dos Tronos","original_name":"Game of Thrones","first_air_date":"2011-04-17","overview":"",
                 "status":"Ended","episode_run_time":[60],"poster_path":"/g.jpg","genres":[{"id":10765},{"id":18},{"id":10759}],
                 "created_by":[{"name":"David Benioff"},{"name":"D. B. Weiss"}],
                 "seasons":[{"season_number":0,"episode_count":50,"name":"Especiais"},{"season_number":1,"episode_count":10,"name":"Temporada 1"},
                            {"season_number":2,"episode_count":10,"name":"Season 2"},{"season_number":3,"episode_count":10,"name":"A Tempestade"},
                            {"season_number":4,"episode_count":0,"name":"Temporada 4"}],
                 "credits":{"cast":[{"name":"Emilia Clarke","order":0}],"crew":[]}}
                """,
        });

        var d = (await tmdb.ObterAsync("serie/1399", Ct))!.Dados;

        Assert.Equal(SituacaoPublicacao.Finalizada, d.SituacaoPublicacao);
        Assert.Null(d.Sinopse);
        Assert.Equal([1, 2, 3], d.TemporadasOuVazio.Select(t => t.Numero));
        Assert.Equal([null, null, "A Tempestade"], d.TemporadasOuVazio.Select(t => t.Titulo));
        Assert.All(d.TemporadasOuVazio, t => Assert.Equal(60, t.DuracaoMediaEpisodioMin));
        Assert.Equal(["ficcao-cientifica", "fantasia", "drama", "acao", "aventura"], d.Generos);
        Assert.Equal(2, d.CreditosOuVazio.Count(c => c.Papel == PapelCredito.Criador));
        Assert.Empty(ValidacaoObra.Validar(d, 2026));
    }

    [Theory]
    [InlineData("Returning Series", SituacaoPublicacao.EmAndamento)]
    [InlineData("In Production", SituacaoPublicacao.EmAndamento)]
    [InlineData("Canceled", SituacaoPublicacao.Cancelada)]
    [InlineData("Ended", SituacaoPublicacao.Finalizada)]
    public void Tmdb_situacao_da_serie(string status, SituacaoPublicacao esperada) =>
        Assert.Equal(esperada, CatalogoTmdb.Situacao(status));

    [Theory]
    [InlineData("filme/abc")]
    [InlineData("603")]
    [InlineData("livro/603")]
    [InlineData("filme/999")]
    public async Task Tmdb_id_invalido_ou_inexistente_e_nulo(string id)
    {
        var (tmdb, _) = Tmdb([]);
        Assert.Null(await tmdb.ObterAsync(id, Ct));
    }

    [Fact]
    public async Task Open_library_busca_por_titulo_ou_isbn_com_capa_pelo_id()
    {
        const string busca = """
            {"numFound":2,"docs":[
              {"key":"/works/OL27448W","title":"\u0098O \u009cSenhor  dos Anéis","author_name":["J.R.R. Tolkien"],"first_publish_year":1954,"cover_i":14625765},
              {"key":"/authors/OL1A","title":"Não é obra"}]}
            """;
        var (ol, http) = OpenLibrary(new() { ["/search.json"] = busca });

        var obras = await ol.BuscarAsync("senhor dos aneis", null, Ct);

        var obra = Assert.Single(obras);
        Assert.Equal(("OL27448W", "J.R.R. Tolkien", 1954), (obra.IdExterno, obra.CreditoPrincipal, obra.Ano));
        Assert.Equal("O Senhor dos Anéis", obra.Titulo); // sem os marcadores de controle dos catálogos de biblioteca
        Assert.Equal("https://covers.openlibrary.org/b/id/14625765-M.jpg", obra.Capa);
        Assert.Contains("lang=pt", http.Pedidos[0], StringComparison.Ordinal);

        await ol.BuscarAsync("978-85-359-0277-8", null, Ct);
        Assert.Contains("q=isbn%3A9788535902778", http.Pedidos[^1], StringComparison.Ordinal);

        Assert.Empty(await ol.BuscarAsync("matrix", TipoObra.Filme, Ct));
    }

    [Fact]
    public async Task Open_library_detalhe_junta_busca_e_obra()
    {
        var (ol, _) = OpenLibrary(new()
        {
            ["/search.json"] = """
                {"docs":[{"key":"/works/OL27448W","title":"The Lord of the Rings","author_name":["J.R.R. Tolkien"],
                          "first_publish_year":1954,"cover_i":14625765,"number_of_pages_median":1193}]}
                """,
            ["/works/OL27448W.json"] = """
                {"title":"The Lord of the Rings","description":{"type":"/type/text","value":"Uma jornada à Montanha da Perdição."},
                 "subjects":["Fantasy fiction","Middle Earth (Imaginary place)","Fiction, fantasy, epic","Adventure stories"],"covers":[1]}
                """,
        });

        var detalhe = await ol.ObterAsync("OL27448W", Ct);

        var d = detalhe!.Dados;
        Assert.Equal((TipoObra.Livro, "The Lord of the Rings", 1954, 1193), (d.Tipo, d.Titulo, d.Ano, d.TotalPaginas));
        Assert.Equal("Uma jornada à Montanha da Perdição.", d.Sinopse);
        Assert.Equal(["fantasia", "aventura"], d.Generos);
        Assert.Equal(PapelCredito.Autor, Assert.Single(d.CreditosOuVazio).Papel);
        Assert.Equal("https://covers.openlibrary.org/b/id/14625765-M.jpg", detalhe.Capa);
        Assert.Empty(ValidacaoObra.Validar(d, 2026));

        Assert.Null(await ol.ObterAsync("OL1A", Ct));
        Assert.Null(await ol.ObterAsync("../x", Ct));
    }

    [Fact]
    public void Capas_externas_viram_variantes_pela_url()
    {
        var tmdb = CapasExternas.Imagem("https://image.tmdb.org/t/p/w342/m.jpg")!;
        Assert.Equal(["https://image.tmdb.org/t/p/w154/m.jpg", "https://image.tmdb.org/t/p/w342/m.jpg", "https://image.tmdb.org/t/p/w780/m.jpg"],
            tmdb.Variantes.Select(v => v.Url));

        var ol = CapasExternas.Imagem("https://covers.openlibrary.org/b/id/123-M.jpg")!;
        Assert.Equal(["https://covers.openlibrary.org/b/id/123-M.jpg", "https://covers.openlibrary.org/b/id/123-L.jpg"], ol.Variantes.Select(v => v.Url));

        Assert.Single(CapasExternas.Imagem("https://exemplo.org/capa.png")!.Variantes);
        Assert.Null(CapasExternas.Imagem(null));
    }
}
