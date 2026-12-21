using System.Security.Claims;
using Clio.Domain.Acervos;
using Clio.Domain.Obras;
using Clio.Infrastructure.Busca;
using Clio.Infrastructure.Catalogo;
using Clio.Infrastructure.Imagens;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Clio.Api.Endpoints;

/// <summary>Busca global (docs/03 §2.4).</summary>
internal static class BuscaEndpoints
{
    public static RouteGroupBuilder MapBuscaEndpoints(this RouteGroupBuilder v1)
    {
        v1.MapGet("/busca", async Task<Results<Ok<BuscaResposta>, ValidationProblem, UnauthorizedHttpResult>> (
            string? q, string? tipo, ClaimsPrincipal principal, ServicoBusca servico, UrlsImagem urls, CancellationToken ct) =>
        {
            if (!Guid.TryParse(principal.FindFirstValue("sub"), out var usuarioId))
            {
                return TypedResults.Unauthorized();
            }

            if (q is { Length: > ServicoBusca.TermoMaximo })
            {
                return TypedResults.ValidationProblem(
                    new Dictionary<string, string[]> { ["q"] = [$"A busca pode ter até {ServicoBusca.TermoMaximo} caracteres."] });
            }

            TipoObra? acervo = null;
            if (!string.IsNullOrEmpty(tipo))
            {
                if (!CodigoEnum.TentarLer<TipoObra>(tipo, out var lido))
                {
                    return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["tipo"] = ["Acervo desconhecido."] });
                }

                acervo = lido;
            }

            var resultado = await servico.BuscarAsync(q ?? "", acervo, usuarioId, ct);
            return TypedResults.Ok(BuscaResposta.De(resultado, urls));
        })
        .RequireAuthorization()
        .WithTags("Busca")
        .WithName("Buscar")
        .WithDescription("tipo: código do acervo (livro, filme, serie), opcional.")
        .WithSummary("Busca obras no catálogo local (tolera acento e erro de digitação) e nas fontes externas configuradas. Termos com menos de 2 letras não trazem resultados.");

        return v1;
    }
}

internal sealed record ObraExternaResposta(
    FonteExterna Fonte, string IdExterno, TipoObra Tipo, string Titulo, string? TituloOriginal, int? Ano, string? CreditoPrincipal,
    ImagemResposta? Capa)
{
    public static ObraExternaResposta De(ObraExterna o) =>
        new(o.Fonte, o.IdExterno, o.Tipo, o.Titulo, o.TituloOriginal, o.Ano, o.CreditoPrincipal, ImagemResposta.De(CapasExternas.Imagem(o.Capa)));
}

internal sealed record ExternoResposta(SituacaoExterna Situacao, IReadOnlyList<ObraExternaResposta> Obras);

internal sealed record BuscaResposta(string Termo, IReadOnlyList<ObraResumoResposta> Obras, ExternoResposta Externo)
{
    public static BuscaResposta De(ResultadoBusca r, UrlsImagem urls) => new(
        r.Termo,
        [.. r.Obras.Select(o => ObraResumoResposta.De(o, urls))],
        new ExternoResposta(r.SituacaoExterna, [.. r.ObrasExternas.Select(ObraExternaResposta.De)]));
}
