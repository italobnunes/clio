using System.Security.Claims;
using Clio.Domain.Acervos;
using Clio.Domain.Estatisticas;
using Clio.Infrastructure.Estatisticas;
using Clio.Infrastructure.Imagens;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Clio.Api.Endpoints;

/// <summary>Pergaminho do Tempo (docs/03 §2.2), Clepsidra mínima e metas anuais (docs/04 §7).</summary>
internal static class TempoEndpoints
{
    private const int AnoMinimo = 1900;
    private const int AnoMaximo = 9999;

    public static RouteGroupBuilder MapTempoEndpoints(this RouteGroupBuilder v1)
    {
        v1.MapGet("/pergaminho", async Task<Results<Ok<PergaminhoResposta>, ValidationProblem, UnauthorizedHttpResult>> (
            int? ano, string? acervo, ClaimsPrincipal principal, ServicoTempo servico, UrlsImagem urls, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            var erros = new Dictionary<string, string[]>();
            TipoObra? tipo = null;
            if (!string.IsNullOrEmpty(acervo))
            {
                if (CodigoEnum.TentarLer<TipoObra>(acervo, out var lido))
                {
                    tipo = lido;
                }
                else
                {
                    erros["acervo"] = ["Acervo desconhecido."];
                }
            }

            ValidarAno(ano, erros);
            if (erros.Count > 0)
            {
                return TypedResults.ValidationProblem(erros, title: "Confira os filtros.");
            }

            return TypedResults.Ok(PergaminhoResposta.De(await servico.PergaminhoAsync(usuarioId, ano, tipo, ct), urls));
        })
        .RequireAuthorization()
        .WithTags("Tempo")
        .WithName("ObterPergaminho")
        .WithDescription(
            "ano: o ano a mostrar (vazio = o mais recente com conclusões). acervo: livro, filme ou serie (vazio = todos). " +
            "Cada entrada é um ciclo concluído: releituras aparecem de novo, cada uma na sua data. Séries reabertas por novidade " +
            "contam pela última vez que ficaram em dia (emDia). anos lista os anos com conclusões, para carregar o próximo.")
        .WithSummary("Ciclos concluídos de um ano, do mais recente ao mais antigo.");

        v1.MapGet("/clepsidra", async Task<Results<Ok<ClepsidraResposta>, ValidationProblem, UnauthorizedHttpResult>> (
            int? ano, ClaimsPrincipal principal, ServicoTempo servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            var erros = new Dictionary<string, string[]>();
            ValidarAno(ano, erros);
            if (erros.Count > 0)
            {
                return TypedResults.ValidationProblem(erros, title: "Confira o ano.");
            }

            return TypedResults.Ok(ClepsidraResposta.De(await servico.ClepsidraAsync(usuarioId, ano, ct)));
        })
        .RequireAuthorization()
        .WithTags("Tempo")
        .WithName("ObterClepsidra")
        .WithSummary("Ciclos concluídos no ano por acervo, com a meta de cada um (ano vazio = o atual, no fuso do perfil).");

        var metas = v1.MapGroup("/metas/{ano:int}/{acervo}").RequireAuthorization().WithTags("Tempo");

        metas.MapPut("", async Task<Results<Ok<ClepsidraResposta>, ValidationProblem, UnauthorizedHttpResult>> (
            int ano, string acervo, DefinirMetaRequisicao requisicao, ClaimsPrincipal principal, ServicoTempo servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            if (!CodigoEnum.TentarLer<TipoObra>(acervo, out var tipo))
            {
                return Invalido("acervo", "Acervo desconhecido.");
            }

            if (await servico.DefinirMetaAsync(usuarioId, ano, tipo, requisicao.Alvo, ct) is { } erro)
            {
                return Invalido(erro.Campo, erro.Mensagem);
            }

            return TypedResults.Ok(ClepsidraResposta.De(await servico.ClepsidraAsync(usuarioId, ano, ct)));
        })
        .WithName("DefinirMeta")
        .WithSummary($"Cria ou troca a meta do acervo no ano (este ano ou o próximo; alvo de {Meta.AlvoMinimo} a {Meta.AlvoMaximo} ciclos). Devolve a Clepsidra do ano.");

        metas.MapDelete("", async Task<Results<Ok<ClepsidraResposta>, ValidationProblem, UnauthorizedHttpResult>> (
            int ano, string acervo, ClaimsPrincipal principal, ServicoTempo servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            if (!CodigoEnum.TentarLer<TipoObra>(acervo, out var tipo))
            {
                return Invalido("acervo", "Acervo desconhecido.");
            }

            if (await servico.RemoverMetaAsync(usuarioId, ano, tipo, ct) is { } erro)
            {
                return Invalido("ano", erro);
            }

            return TypedResults.Ok(ClepsidraResposta.De(await servico.ClepsidraAsync(usuarioId, ano, ct)));
        })
        .WithName("RemoverMeta")
        .WithSummary("Tira a meta do acervo no ano (este ano ou o próximo). Devolve a Clepsidra do ano.");

        return v1;
    }

    private static void ValidarAno(int? ano, Dictionary<string, string[]> erros)
    {
        if (ano is < AnoMinimo or > AnoMaximo)
        {
            erros["ano"] = [$"O ano vai de {AnoMinimo} a {AnoMaximo}."];
        }
    }

    private static ValidationProblem Invalido(string campo, string mensagem) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [campo] = [mensagem] }, title: "Confira a meta.");

    private static Guid? UsuarioId(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue("sub"), out var id) ? id : null;
}

internal sealed record DefinirMetaRequisicao(int Alvo);

internal sealed record ObraPergaminhoResposta(Guid Id, TipoObra Tipo, string Titulo, int? Ano, ImagemResposta? Capa);

internal sealed record EntradaPergaminhoResposta(
    Guid CicloId,
    Guid RegistroId,
    ObraPergaminhoResposta Obra,
    int Ciclo,
    DataResposta Data,
    bool Releitura,
    bool EmDia,
    decimal? Nota,
    bool Favorito);

internal sealed record PergaminhoResposta(int Ano, IReadOnlyList<EntradaPergaminhoResposta> Entradas, IReadOnlyList<int> Anos)
{
    public static PergaminhoResposta De(Pergaminho p, UrlsImagem urls) => new(
        p.Ano,
        [.. p.Entradas.Select(e => new EntradaPergaminhoResposta(
            e.Ciclo.Id,
            e.Registro.Id,
            new ObraPergaminhoResposta(e.Obra.Id, e.Obra.Tipo, e.Obra.Titulo, e.Obra.Ano,
                ImagemResposta.De(urls.Capa(e.Obra.Id, e.Obra.CapaVersao, e.Obra.CapaOrigem))),
            e.Ciclo.Numero,
            DataResposta.De(e.Data)!,
            e.Releitura,
            e.EmDia,
            e.Registro.Nota,
            e.Registro.Favorito))],
        p.Anos);
}

internal sealed record TotalAcervoResposta(TipoObra Acervo, int Concluidos, int? Meta);

internal sealed record ClepsidraResposta(int Ano, int AnoAtual, IReadOnlyList<TotalAcervoResposta> Acervos)
{
    public static ClepsidraResposta De(Clepsidra c) =>
        new(c.Ano, c.AnoAtual, [.. c.Acervos.Select(a => new TotalAcervoResposta(a.Acervo, a.Concluidos, a.Meta))]);
}
