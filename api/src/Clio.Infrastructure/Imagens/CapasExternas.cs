using System.Text.RegularExpressions;

namespace Clio.Infrastructure.Imagens;

/// <summary>
/// Capas carregadas direto do catálogo de origem (docs/10 §3.6). As fontes conhecidas servem
/// vários tamanhos pela própria URL: TMDB por largura (w154, w342, w780) e Open Library por
/// letra (M, L). Larguras da Open Library são aproximadas; servem só para o srcset escolher.
/// </summary>
public static partial class CapasExternas
{
    public static ImagemPublica? Imagem(string? url)
    {
        if (string.IsNullOrEmpty(url))
        {
            return null;
        }

        if (Tmdb().Match(url) is { Success: true } t)
        {
            return Variantes([154, 342, 780], l => $"{t.Groups[1].Value}w{l}{t.Groups[2].Value}");
        }

        if (OpenLibrary().Match(url) is { Success: true } o)
        {
            return new ImagemPublica([
                new VarianteImagem(180, 270, $"{o.Groups[1].Value}-M.jpg"),
                new VarianteImagem(500, 750, $"{o.Groups[1].Value}-L.jpg"),
            ]);
        }

        return new ImagemPublica([new VarianteImagem(320, 480, url)]);
    }

    private static ImagemPublica Variantes(int[] larguras, Func<int, string> url) =>
        new([.. larguras.Select(l => new VarianteImagem(l, (int)Math.Round(l * 1.5), url(l)))]);

    [GeneratedRegex(@"^(https://image\.tmdb\.org/t/p/)w\d+(/[^/]+)$")]
    private static partial Regex Tmdb();

    [GeneratedRegex(@"^(https://covers\.openlibrary\.org/b/id/\d+)-[SML]\.jpg$")]
    private static partial Regex OpenLibrary();
}
