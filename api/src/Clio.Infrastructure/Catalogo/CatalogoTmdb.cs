using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Clio.Domain.Acervos;
using Clio.Domain.Obras;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Clio.Infrastructure.Catalogo;

/// <summary>
/// Filmes e séries no TMDB (docs/10 §3.5). Uso gratuito só não comercial, com atribuição
/// visível; dados guardados por no máximo 6 meses (ver Obra.SincronizadaEm). O ID externo
/// leva o acervo ("filme/603", "serie/1399"), porque filmes e séries têm numerações próprias.
/// </summary>
public sealed class CatalogoTmdb(HttpClient http, IOptions<OpcoesCatalogos> opcoes, IMemoryCache cache, TimeProvider relogio) : ICatalogoExterno
{
    private const int PorAcervo = 6;
    private const int MaximoElenco = 5;
    private const int MaximoLancamentos = 20;
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private OpcoesTmdb Tmdb => opcoes.Value.Tmdb;

    public FonteExterna Fonte => FonteExterna.Tmdb;

    public IReadOnlySet<TipoObra> Tipos { get; } = new HashSet<TipoObra> { TipoObra.Filme, TipoObra.Serie };

    public async Task<IReadOnlyList<ObraExterna>> BuscarAsync(string termo, TipoObra? tipo, CancellationToken ct)
    {
        var chave = $"tmdb|{tipo}|{termo.ToLowerInvariant()}";
        if (cache.TryGetValue(chave, out IReadOnlyList<ObraExterna>? guardadas) && guardadas is not null)
        {
            return guardadas;
        }

        var filmes = tipo is null or TipoObra.Filme ? BuscarFilmesAsync(termo, ct) : Task.FromResult<List<ObraExterna>>([]);
        var series = tipo is null or TipoObra.Serie ? BuscarSeriesAsync(termo, ct) : Task.FromResult<List<ObraExterna>>([]);
        IReadOnlyList<ObraExterna> obras = [.. await filmes, .. await series];

        cache.Set(chave, obras, TimeSpan.FromMinutes(opcoes.Value.MinutosCacheBusca));
        return obras;
    }

    private async Task<List<ObraExterna>> BuscarFilmesAsync(string termo, CancellationToken ct)
    {
        var pagina = await http.GetFromJsonAsync<Pagina<FilmeResumo>>(
            $"search/movie?query={Uri.EscapeDataString(termo)}&language={Tmdb.Idioma}&include_adult=false", Json, ct);
        return [.. (pagina?.Results ?? []).Take(PorAcervo).Select(f => new ObraExterna(
            Fonte, $"filme/{f.Id}", TipoObra.Filme, TextoExterno.Limpar(f.Title) ?? "", TextoExterno.Limpar(f.OriginalTitle), Ano(f.ReleaseDate), null, Poster(f.PosterPath)))
            .Where(o => o.Titulo.Length > 0)];
    }

    private async Task<List<ObraExterna>> BuscarSeriesAsync(string termo, CancellationToken ct)
    {
        var pagina = await http.GetFromJsonAsync<Pagina<SerieResumo>>(
            $"search/tv?query={Uri.EscapeDataString(termo)}&language={Tmdb.Idioma}&include_adult=false", Json, ct);
        return [.. (pagina?.Results ?? []).Take(PorAcervo).Select(s => new ObraExterna(
            Fonte, $"serie/{s.Id}", TipoObra.Serie, TextoExterno.Limpar(s.Name) ?? "", TextoExterno.Limpar(s.OriginalName), Ano(s.FirstAirDate), null, Poster(s.PosterPath)))
            .Where(o => o.Titulo.Length > 0)];
    }

    /// <summary>
    /// Estreias dos últimos dias (filmes lançados no Brasil, no cinema ou no streaming; séries pela
    /// primeira exibição), das mais populares para as menos. Fica em cache por horas: muda pouco.
    /// </summary>
    public async Task<IReadOnlyList<ObraExterna>> LancamentosAsync(TipoObra tipo, CancellationToken ct)
    {
        if (!Tipos.Contains(tipo))
        {
            return [];
        }

        var hoje = DateOnly.FromDateTime(relogio.GetUtcNow().UtcDateTime);
        var chave = $"tmdb|lancamentos|{tipo}|{hoje:yyyy-MM-dd}";
        if (cache.TryGetValue(chave, out IReadOnlyList<ObraExterna>? guardadas) && guardadas is not null)
        {
            return guardadas;
        }

        var de = hoje.AddDays(-opcoes.Value.DiasLancamentos).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        // Relançamentos no Brasil contam como estreia lá; a primeira estreia no mundo também precisa ser recente.
        var estreiaMundial = hoje.AddDays(-opcoes.Value.DiasLancamentos - 180).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var ate = hoje.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        IReadOnlyList<ObraExterna> obras;
        if (tipo == TipoObra.Filme)
        {
            var pagina = await http.GetFromJsonAsync<Pagina<FilmeResumo>>(
                $"discover/movie?language={Tmdb.Idioma}&region=BR&watch_region=BR&with_release_type=2|3|4&release_date.gte={de}&release_date.lte={ate}&primary_release_date.gte={estreiaMundial}" +
                "&sort_by=popularity.desc&include_adult=false&include_video=false", Json, ct);
            obras = [.. (pagina?.Results ?? []).Select(f => new ObraExterna(
                Fonte, $"filme/{f.Id}", TipoObra.Filme, TextoExterno.Limpar(f.Title) ?? "", TextoExterno.Limpar(f.OriginalTitle), Ano(f.ReleaseDate), null, Poster(f.PosterPath)))
                .Where(o => o.Titulo.Length > 0 && o.Capa is not null).Take(MaximoLancamentos)];
        }
        else
        {
            var pagina = await http.GetFromJsonAsync<Pagina<SerieResumo>>(
                $"discover/tv?language={Tmdb.Idioma}&first_air_date.gte={de}&first_air_date.lte={ate}" +
                "&sort_by=popularity.desc&include_adult=false&include_null_first_air_dates=false", Json, ct);
            obras = [.. (pagina?.Results ?? []).Select(s => new ObraExterna(
                Fonte, $"serie/{s.Id}", TipoObra.Serie, TextoExterno.Limpar(s.Name) ?? "", TextoExterno.Limpar(s.OriginalName), Ano(s.FirstAirDate), null, Poster(s.PosterPath)))
                .Where(o => o.Titulo.Length > 0 && o.Capa is not null).Take(MaximoLancamentos)];
        }

        cache.Set(chave, obras, TimeSpan.FromMinutes(opcoes.Value.MinutosCacheLancamentos));
        return obras;
    }

    public async Task<DetalheExterno?> ObterAsync(string idExterno, CancellationToken ct)
    {
        var partes = idExterno.Split('/');
        if (partes.Length != 2 || !int.TryParse(partes[1], NumberStyles.None, CultureInfo.InvariantCulture, out var id))
        {
            return null;
        }

        return partes[0] switch
        {
            "filme" => await ObterFilmeAsync(id, ct),
            "serie" => await ObterSerieAsync(id, ct),
            _ => null,
        };
    }

    private async Task<DetalheExterno?> ObterFilmeAsync(int id, CancellationToken ct)
    {
        var f = await LerAsync<FilmeDetalhe>($"movie/{id}?language={Tmdb.Idioma}&append_to_response=credits", ct);
        if (f is null)
        {
            return null;
        }

        var crew = f.Credits?.Crew ?? [];
        var creditos = new List<NovoCredito>();
        creditos.AddRange(crew.Where(c => c.Job == "Director").Take(2).Select(c => new NovoCredito(TextoExterno.Limpar(c.Name), PapelCredito.Diretor)));
        creditos.AddRange(crew.Where(c => c.Job is "Screenplay" or "Writer").DistinctBy(c => c.Name).Take(2)
            .Select(c => new NovoCredito(TextoExterno.Limpar(c.Name), PapelCredito.Roteirista)));
        creditos.AddRange(Elenco(f.Credits));

        var dados = new NovaObra(
            TipoObra.Filme, TextoExterno.Limpar(f.Title), TextoExterno.Limpar(f.OriginalTitle), Ano(f.ReleaseDate), Sinopse(f.Overview),
            DuracaoMin: f.Runtime is > 0 ? f.Runtime : null,
            Creditos: creditos,
            Generos: GenerosExternos.DoTmdb((f.Genres ?? []).Select(g => g.Id)));
        return new DetalheExterno(dados, Poster(f.PosterPath));
    }

    private async Task<DetalheExterno?> ObterSerieAsync(int id, CancellationToken ct)
    {
        var s = await LerAsync<SerieDetalhe>($"tv/{id}?language={Tmdb.Idioma}&append_to_response=credits", ct);
        if (s is null)
        {
            return null;
        }

        var duracao = (s.EpisodeRunTime ?? []).FirstOrDefault(m => m > 0) is var d and > 0 ? d : (int?)null;
        var temporadas = (s.Seasons ?? [])
            .Where(t => t.SeasonNumber >= 1 && t.EpisodeCount >= 1)
            .Select(t => new NovaTemporada(t.SeasonNumber, t.EpisodeCount, TituloTemporada(t), duracao))
            .ToList();

        var creditos = new List<NovoCredito>();
        creditos.AddRange((s.CreatedBy ?? []).Take(3).Select(c => new NovoCredito(TextoExterno.Limpar(c.Name), PapelCredito.Criador)));
        creditos.AddRange(Elenco(s.Credits));

        var dados = new NovaObra(
            TipoObra.Serie, TextoExterno.Limpar(s.Name), TextoExterno.Limpar(s.OriginalName), Ano(s.FirstAirDate), Sinopse(s.Overview),
            SituacaoPublicacao: Situacao(s.Status),
            Temporadas: temporadas,
            Creditos: creditos,
            Generos: GenerosExternos.DoTmdb((s.Genres ?? []).Select(g => g.Id)));
        return new DetalheExterno(dados, Poster(s.PosterPath));
    }

    private async Task<T?> LerAsync<T>(string caminho, CancellationToken ct)
    {
        using var resposta = await http.GetAsync(caminho, ct);
        if (resposta.StatusCode == HttpStatusCode.NotFound)
        {
            return default;
        }

        resposta.EnsureSuccessStatusCode();
        return await resposta.Content.ReadFromJsonAsync<T>(Json, ct);
    }

    private static IEnumerable<NovoCredito> Elenco(Creditos? creditos) =>
        (creditos?.Cast ?? []).OrderBy(c => c.Order).Take(MaximoElenco).Select(c => new NovoCredito(TextoExterno.Limpar(c.Name), PapelCredito.Elenco));

    /// <summary>"Returning Series", "In Production"… seguem em andamento; "Ended" e "Canceled" fecham.</summary>
    public static SituacaoPublicacao Situacao(string? status) => status switch
    {
        "Ended" => SituacaoPublicacao.Finalizada,
        "Canceled" => SituacaoPublicacao.Cancelada,
        _ => SituacaoPublicacao.EmAndamento,
    };

    /// <summary>Só guarda o nome da temporada quando diz algo além de "Temporada 2".</summary>
    private static string? TituloTemporada(Temporada t)
    {
        var nome = TextoExterno.Limpar(t.Name);
        return string.IsNullOrEmpty(nome)
            || nome.Equals($"Temporada {t.SeasonNumber}", StringComparison.OrdinalIgnoreCase)
            || nome.Equals($"Season {t.SeasonNumber}", StringComparison.OrdinalIgnoreCase)
            ? null
            : nome;
    }

    internal static int? Ano(string? data) =>
        data is { Length: >= 4 } && int.TryParse(data.AsSpan(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var ano) && ano > 0
            ? ano
            : null;

    private static string? Sinopse(string? texto)
    {
        var limpo = TextoExterno.Limpar(texto, manterLinhas: true);
        return limpo is null ? null : limpo.Length > ValidacaoObra.SinopseMaxima ? limpo[..ValidacaoObra.SinopseMaxima] : limpo;
    }

    /// <summary>Pôster na largura do meio (w342); as outras saem trocando o tamanho na URL.</summary>
    private string? Poster(string? caminho) => string.IsNullOrEmpty(caminho) ? null : $"{Tmdb.UrlImagens.TrimEnd('/')}/w342{caminho}";

    private sealed record Pagina<T>(List<T>? Results);

    private sealed record FilmeResumo(int Id, string? Title, string? OriginalTitle, string? ReleaseDate, string? PosterPath);

    private sealed record SerieResumo(int Id, string? Name, string? OriginalName, string? FirstAirDate, string? PosterPath);

    private sealed record Genero(int Id);

    private sealed record Pessoa(string Name, string? Job, int Order);

    private sealed record Creditos(List<Pessoa>? Cast, List<Pessoa>? Crew);

    private sealed record Temporada(int SeasonNumber, int EpisodeCount, string? Name);

    private sealed record Criador(string Name);

    private sealed record FilmeDetalhe(
        int Id, string? Title, string? OriginalTitle, string? ReleaseDate, string? Overview, int? Runtime,
        string? PosterPath, List<Genero>? Genres, Creditos? Credits);

    private sealed record SerieDetalhe(
        int Id, string? Name, string? OriginalName, string? FirstAirDate, string? Overview, string? Status,
        List<int>? EpisodeRunTime, string? PosterPath, List<Genero>? Genres, List<Criador>? CreatedBy,
        List<Temporada>? Seasons, Creditos? Credits);
}
