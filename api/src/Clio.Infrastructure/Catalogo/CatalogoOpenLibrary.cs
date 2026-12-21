using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Clio.Domain.Acervos;
using Clio.Domain.Obras;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Clio.Infrastructure.Catalogo;

/// <summary>
/// Livros na Open Library (docs/10 §3.5): sem chave. O ID externo é a obra ("OL27448W"), não uma
/// edição. Um termo que é ISBN busca pelo ISBN. Capas pelo ID da capa, que não tem limite de
/// requisições (por ISBN, o limite é de 100 a cada 5 minutos).
/// </summary>
public sealed class CatalogoOpenLibrary(HttpClient http, IOptions<OpcoesCatalogos> opcoes, IMemoryCache cache) : ICatalogoExterno
{
    private const int Limite = 8;
    private const string Campos = "key,title,author_name,first_publish_year,cover_i,number_of_pages_median";
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public FonteExterna Fonte => FonteExterna.OpenLibrary;

    public IReadOnlySet<TipoObra> Tipos { get; } = new HashSet<TipoObra> { TipoObra.Livro };

    public async Task<IReadOnlyList<ObraExterna>> BuscarAsync(string termo, TipoObra? tipo, CancellationToken ct)
    {
        if (tipo is not null and not TipoObra.Livro)
        {
            return [];
        }

        var chave = $"openlibrary|{termo.ToLowerInvariant()}";
        if (cache.TryGetValue(chave, out IReadOnlyList<ObraExterna>? guardadas) && guardadas is not null)
        {
            return guardadas;
        }

        var consulta = Isbn.Normalizar(termo) is { } isbn ? $"isbn:{isbn}" : termo;
        var resposta = await http.GetFromJsonAsync<Busca>(
            $"search.json?q={Uri.EscapeDataString(consulta)}&fields={Campos}&limit={Limite}&lang=pt", Json, ct);

        IReadOnlyList<ObraExterna> obras = [.. (resposta?.Docs ?? [])
            .Where(d => IdDaObra(d.Key) is not null && TextoExterno.Limpar(d.Title) is not null)
            .Select(d => new ObraExterna(
                Fonte, IdDaObra(d.Key)!, TipoObra.Livro, TextoExterno.Limpar(d.Title)!, null, d.FirstPublishYear,
                TextoExterno.Limpar(d.AuthorName?.FirstOrDefault()), Capa(d.CoverI)))];

        cache.Set(chave, obras, TimeSpan.FromMinutes(opcoes.Value.MinutosCacheBusca));
        return obras;
    }

    public async Task<DetalheExterno?> ObterAsync(string idExterno, CancellationToken ct)
    {
        if (!idExterno.StartsWith("OL", StringComparison.Ordinal) || !idExterno.EndsWith('W') || idExterno.Any(c => !char.IsAsciiLetterOrDigit(c)))
        {
            return null;
        }

        // A busca traz autores, ano e páginas já resolvidos; a obra traz a descrição e os assuntos.
        var buscar = http.GetFromJsonAsync<Busca>(
            $"search.json?q={Uri.EscapeDataString($"key:/works/{idExterno}")}&fields={Campos}&limit=1", Json, ct);
        var obter = LerObraAsync(idExterno, ct);

        var doc = (await buscar)?.Docs?.FirstOrDefault();
        var obra = await obter;
        if (obra is null || string.IsNullOrWhiteSpace(obra.Title ?? doc?.Title))
        {
            return null;
        }

        var dados = new NovaObra(
            TipoObra.Livro,
            TextoExterno.Limpar(obra.Title ?? doc?.Title),
            Ano: doc?.FirstPublishYear,
            Sinopse: Descricao(obra.Description),
            TotalPaginas: doc?.NumberOfPagesMedian is > 0 and <= 20000 ? doc.NumberOfPagesMedian : null,
            Creditos: [.. (doc?.AuthorName ?? []).Take(3).Select(a => new NovoCredito(TextoExterno.Limpar(a), PapelCredito.Autor))],
            Generos: GenerosExternos.DosAssuntos(obra.Subjects ?? []));
        return new DetalheExterno(dados, Capa(doc?.CoverI ?? obra.Covers?.FirstOrDefault(c => c > 0)));
    }

    private async Task<Obra?> LerObraAsync(string id, CancellationToken ct)
    {
        using var resposta = await http.GetAsync($"works/{id}.json", ct);
        if (resposta.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        resposta.EnsureSuccessStatusCode();
        return await resposta.Content.ReadFromJsonAsync<Obra>(Json, ct);
    }

    /// <summary>"/works/OL27448W" → "OL27448W".</summary>
    private static string? IdDaObra(string? chave) =>
        chave is not null && chave.StartsWith("/works/", StringComparison.Ordinal) ? chave["/works/".Length..] : null;

    /// <summary>A descrição vem como texto ou como { "type": ..., "value": ... }.</summary>
    private static string? Descricao(JsonElement? descricao)
    {
        var texto = descricao switch
        {
            { ValueKind: JsonValueKind.String } d => d.GetString(),
            { ValueKind: JsonValueKind.Object } d when d.TryGetProperty("value", out var v) => v.GetString(),
            _ => null,
        };
        texto = TextoExterno.Limpar(texto, manterLinhas: true);
        return texto is null ? null : texto.Length > ValidacaoObra.SinopseMaxima ? texto[..ValidacaoObra.SinopseMaxima] : texto;
    }

    private string? Capa(int? id) =>
        id is > 0 ? $"{opcoes.Value.OpenLibrary.UrlCapas.TrimEnd('/')}/b/id/{id}-M.jpg" : null;

    private sealed record Busca(List<Documento>? Docs);

    private sealed record Documento(
        string? Key, string? Title, List<string>? AuthorName, int? FirstPublishYear,
        [property: JsonPropertyName("cover_i")] int? CoverI, int? NumberOfPagesMedian);

    private sealed record Obra(string? Title, JsonElement? Description, List<string>? Subjects, List<int>? Covers);
}
