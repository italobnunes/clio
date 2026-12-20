using Clio.Domain.Acervos;

namespace Clio.Api.Endpoints;

internal static class StatusEndpoints
{
    public static RouteGroupBuilder MapStatusEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/status", () => TypedResults.Ok(new StatusResposta(
                Nome: "Clio",
                Versao: typeof(StatusEndpoints).Assembly.GetName().Version?.ToString(3) ?? "0.0.0",
                Acervos: [.. Acervo.Todos.Select(a => new AcervoResposta(
                    a.Tipo, a.NomeTematico, a.NomeFuncional, a.PapeisCredito))])))
            .WithName("ObterStatus")
            .WithSummary("Estado da API e acervos disponíveis (a lista de acervos é aberta: o web monta seletores e formulários a partir dela).");

        return group;
    }
}

internal sealed record StatusResposta(string Nome, string Versao, IReadOnlyList<AcervoResposta> Acervos);

internal sealed record AcervoResposta(TipoObra Tipo, string NomeTematico, string NomeFuncional, IReadOnlyList<PapelCredito> PapeisCredito);
