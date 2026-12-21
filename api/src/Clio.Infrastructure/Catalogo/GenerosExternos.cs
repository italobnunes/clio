namespace Clio.Infrastructure.Catalogo;

/// <summary>De gêneros e assuntos das fontes para os slugs do Clio. O que não tem par fica de fora.</summary>
internal static class GenerosExternos
{
    /// <summary>IDs de gênero do TMDB (filmes e séries usam listas diferentes, com alguns IDs em comum).</summary>
    private static readonly Dictionary<int, string[]> Tmdb = new()
    {
        [28] = ["acao"],
        [12] = ["aventura"],
        [16] = ["animacao"],
        [35] = ["comedia"],
        [80] = ["crime"],
        [99] = ["documentario"],
        [18] = ["drama"],
        [14] = ["fantasia"],
        [36] = ["historia"],
        [27] = ["terror"],
        [10402] = ["musical"],
        [9648] = ["misterio"],
        [10749] = ["romance"],
        [878] = ["ficcao-cientifica"],
        [53] = ["suspense"],
        [10752] = ["guerra"],
        [37] = ["western"],
        [10759] = ["acao", "aventura"], // Action & Adventure (séries)
        [10762] = ["infantil"], // Kids
        [10765] = ["ficcao-cientifica", "fantasia"], // Sci-Fi & Fantasy
        [10768] = ["guerra"], // War & Politics
    };

    /// <summary>Assuntos da Open Library (em inglês, livres): casa por trecho, sem caixa.</summary>
    private static readonly (string Trecho, string Slug)[] Assuntos =
    [
        ("science fiction", "ficcao-cientifica"),
        ("fantasy", "fantasia"),
        ("poetry", "poesia"),
        ("philosophy", "filosofia"),
        ("mythology", "mitologia"),
        ("horror", "terror"),
        ("detective", "misterio"),
        ("mystery", "misterio"),
        ("thriller", "suspense"),
        ("love stories", "romance"),
        ("romance", "romance"),
        ("biography", "biografia"),
        ("young adult", "jovem-adulto"),
        ("juvenile", "infantil"),
        ("children", "infantil"),
        ("war", "guerra"),
        ("history", "historia"),
        ("adventure", "aventura"),
        ("humor", "comedia"),
        ("drama", "drama"),
    ];

    public static IReadOnlyList<string> DoTmdb(IEnumerable<int> ids) =>
        [.. ids.SelectMany(id => Tmdb.GetValueOrDefault(id) ?? []).Distinct()];

    public static IReadOnlyList<string> DosAssuntos(IEnumerable<string> assuntos, int maximo = 3) =>
        [.. assuntos
            .SelectMany(a => Assuntos.Where(p => a.Contains(p.Trecho, StringComparison.OrdinalIgnoreCase)).Select(p => p.Slug))
            .Distinct()
            .Take(maximo)];
}
