using System.Security.Claims;
using Clio.Domain.Acervos;
using Clio.Domain.Biblioteca;
using Clio.Infrastructure.Busca;
using Clio.Infrastructure.Catalogo;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Clio.Api.Endpoints;

/// <summary>
/// Museion, o catálogo (docs/03 §2.3, entrega 1.13). O trilho "Continue de onde parou" vem de
/// GET /v1/biblioteca (aba em curso); aqui ficam os trilhos que dependem do catálogo externo.
/// </summary>
internal static class MuseionEndpoints
{
    public static RouteGroupBuilder MapMuseionEndpoints(this RouteGroupBuilder v1)
    {
        v1.MapGet("/museion/lancamentos", async Task<Results<Ok<LancamentosResposta>, ValidationProblem, UnauthorizedHttpResult>> (
            string? acervo, ClaimsPrincipal principal, ServicoLancamentos servico, CancellationToken ct) =>
        {
            if (!Guid.TryParse(principal.FindFirstValue("sub"), out var usuarioId))
            {
                return TypedResults.Unauthorized();
            }

            TipoObra? tipo = null;
            if (!string.IsNullOrEmpty(acervo))
            {
                if (!CodigoEnum.TentarLer<TipoObra>(acervo, out var lido))
                {
                    return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["acervo"] = ["Acervo desconhecido."] });
                }

                tipo = lido;
            }

            var resultado = await servico.ListarAsync(tipo, usuarioId, ct);
            return TypedResults.Ok(new LancamentosResposta(
                resultado.Situacao,
                servico.Acervos(),
                [.. resultado.Itens.Select(i => new LancamentoResposta(
                    ObraExternaResposta.De(i.Obra), i.ObraId, i.Status is { } s ? new NaBibliotecaResposta(s) : null))]));
        })
        .RequireAuthorization()
        .WithTags("Museion")
        .WithName("ListarLancamentos")
        .WithDescription("acervo: filme ou serie, opcional (sem ele, os dois intercalados). Livros não têm lançamentos por enquanto.")
        .WithSummary("Estreias recentes das fontes externas, das mais populares para as menos, com a obra do Clio e o status na biblioteca quando já existem.");

        return v1;
    }
}

/// <summary>Um lançamento. <c>obraId</c> preenchido = já está no catálogo do Clio; <c>biblioteca</c> = já está na biblioteca.</summary>
internal sealed record LancamentoResposta(ObraExternaResposta Obra, Guid? ObraId, NaBibliotecaResposta? Biblioteca);

/// <summary>Objeto, e não o enum anulável: assim o OpenAPI não marca StatusRegistro inteiro como anulável.</summary>
internal sealed record NaBibliotecaResposta(StatusRegistro Status);

/// <summary><c>acervos</c>: os acervos que têm lançamentos (para as abas de "ver tudo").</summary>
internal sealed record LancamentosResposta(SituacaoExterna Situacao, IReadOnlyList<TipoObra> Acervos, IReadOnlyList<LancamentoResposta> Itens);
