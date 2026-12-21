using Clio.Domain.Acervos;
using Clio.Domain.Obras;

namespace Clio.Infrastructure.Catalogo;

/// <summary>Obra encontrada numa fonte externa, ainda não gravada no catálogo do Clio.</summary>
public sealed record ObraExterna(
    FonteExterna Fonte,
    string IdExterno,
    TipoObra Tipo,
    string Titulo,
    string? TituloOriginal,
    int? Ano,
    string? CreditoPrincipal,
    string? Capa = null);

/// <summary>Tudo o que a fonte sabe da obra, pronto para virar uma obra do Clio.</summary>
public sealed record DetalheExterno(NovaObra Dados, string? Capa);

/// <summary>
/// Adaptador de um catálogo externo (docs/10 §3.5): TMDB (filmes e séries) e Open Library (livros).
/// Cada fonte declara os acervos que cobre. Sem nenhum registrado, a busca usa só o catálogo local.
/// </summary>
public interface ICatalogoExterno
{
    FonteExterna Fonte { get; }

    IReadOnlySet<TipoObra> Tipos { get; }

    /// <summary>Busca por termo; <paramref name="tipo"/> nulo = todos os acervos da fonte.</summary>
    Task<IReadOnlyList<ObraExterna>> BuscarAsync(string termo, TipoObra? tipo, CancellationToken ct);

    /// <summary>Detalhe completo para importar; nulo se a fonte não conhece o ID.</summary>
    Task<DetalheExterno?> ObterAsync(string idExterno, CancellationToken ct);

    /// <summary>
    /// Lançamentos recentes do acervo, os mais populares primeiro (trilho do Museion, docs/03 §2.3).
    /// Fonte sem um feed confiável de lançamentos não devolve nada.
    /// </summary>
    Task<IReadOnlyList<ObraExterna>> LancamentosAsync(TipoObra tipo, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ObraExterna>>([]);
}
