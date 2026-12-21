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
    string? CreditoPrincipal);

/// <summary>
/// Adaptador de um catálogo externo (docs/10 §3.5): TMDB, Google Books, Open Library.
/// Cada fonte declara os acervos que cobre. Os adaptadores chegam na entrega 1.10;
/// sem nenhum registrado, a busca funciona só com o catálogo local.
/// </summary>
public interface ICatalogoExterno
{
    FonteExterna Fonte { get; }

    IReadOnlySet<TipoObra> Tipos { get; }

    Task<IReadOnlyList<ObraExterna>> BuscarAsync(string termo, CancellationToken ct);
}
