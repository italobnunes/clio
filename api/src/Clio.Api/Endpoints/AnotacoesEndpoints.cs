using System.Security.Claims;
using Clio.Domain.Acervos;
using Clio.Domain.Biblioteca;
using Clio.Domain.Contas;
using Clio.Infrastructure.Biblioteca;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Clio.Api.Endpoints;

/// <summary>Anotações "durante" e "final" de cada ciclo, com o selo de spoiler (docs/04 §3).</summary>
internal static class AnotacoesEndpoints
{
    public static RouteGroupBuilder MapAnotacoesEndpoints(this RouteGroupBuilder v1)
    {
        v1.MapGet("/obras/{obraId:guid}/anotacoes", async Task<Results<Ok<AnotacoesResposta>, NotFound, UnauthorizedHttpResult>> (
            Guid obraId, ClaimsPrincipal principal, ServicoAnotacoes servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            return await servico.ListarPorObraAsync(obraId, usuarioId, ct) is { } lista
                ? TypedResults.Ok(AnotacoesResposta.De(lista))
                : TypedResults.NotFound();
        })
        .RequireAuthorization()
        .WithTags("Anotações")
        .WithName("ListarAnotacoesDaObra")
        .WithSummary("Anotações da pessoa na obra, de todos os ciclos (o mais recente primeiro). 404 se a obra não está na biblioteca.");

        v1.MapPost("/registros/{id:guid}/anotacoes", async Task<Results<Created<AnotacaoResposta>, ValidationProblem, NotFound, UnauthorizedHttpResult>> (
            Guid id, NovaAnotacaoRequisicao requisicao, ClaimsPrincipal principal, ServicoAnotacoes servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            var ancora = requisicao.Ancora is { } a ? new Ancora(a.Modo, a.Valor) : (Ancora?)null;
            return await servico.CriarAsync(id, requisicao.Tipo, requisicao.Texto, requisicao.Spoiler, ancora, usuarioId, ct) switch
            {
                ResultadoAnotacao.Ok ok => TypedResults.Created($"/v1/anotacoes/{ok.Anotacao.Anotacao.Id}", AnotacaoResposta.De(ok.Anotacao)),
                ResultadoAnotacao.Recusada r => Invalido(r.Falha),
                _ => TypedResults.NotFound(),
            };
        })
        .RequireAuthorization()
        .ComIdempotencia()
        .WithTags("Anotações")
        .WithName("CriarAnotacao")
        .WithSummary("Anotação no ciclo atual. \"durante\" sem âncora fica no ponto atual; \"final\" só depois de concluir, uma por ciclo.");

        var anotacoes = v1.MapGroup("/anotacoes").RequireAuthorization().WithTags("Anotações");

        anotacoes.MapPatch("/{id:guid}", async Task<Results<Ok<AnotacaoResposta>, ValidationProblem, NotFound, UnauthorizedHttpResult>> (
            Guid id, EditarAnotacaoRequisicao requisicao, ClaimsPrincipal principal, ServicoAnotacoes servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            var ancora = requisicao.Ancora is { } a ? new Ancora(a.Modo, a.Valor) : (Ancora?)null;
            return await servico.EditarAsync(id, requisicao.Texto, requisicao.Spoiler, ancora, usuarioId, ct) switch
            {
                ResultadoAnotacao.Ok ok => TypedResults.Ok(AnotacaoResposta.De(ok.Anotacao)),
                ResultadoAnotacao.Recusada r => Invalido(r.Falha),
                _ => TypedResults.NotFound(),
            };
        })
        .ComIdempotencia()
        .WithName("EditarAnotacao")
        .WithSummary("Muda texto, marca de spoiler ou âncora. Campos ausentes ficam como estão.");

        anotacoes.MapDelete("/{id:guid}", async Task<Results<NoContent, NotFound, UnauthorizedHttpResult>> (
            Guid id, ClaimsPrincipal principal, ServicoAnotacoes servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            return await servico.RemoverAsync(id, usuarioId, ct) ? TypedResults.NoContent() : TypedResults.NotFound();
        })
        .ComIdempotencia()
        .WithName("RemoverAnotacao");

        return v1;
    }

    private static ValidationProblem Invalido(FalhaRegistro.DadoInvalido d) => TypedResults.ValidationProblem(
        new Dictionary<string, string[]> { [d.Campo] = [d.Mensagem] }, title: "Confira a anotação.");

    private static Guid? UsuarioId(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue("sub"), out var id) ? id : null;
}

internal sealed record AncoraRequisicao(ModoProgresso Modo, int Valor);

internal sealed record NovaAnotacaoRequisicao(TipoAnotacao Tipo, string? Texto, bool Spoiler, AncoraRequisicao? Ancora);

internal sealed record EditarAnotacaoRequisicao(string? Texto, bool? Spoiler, AncoraRequisicao? Ancora);

/// <summary>Âncora no modo da época. Em séries, também como temporada e episódio.</summary>
internal sealed record AncoraResposta(ModoProgresso Modo, int Valor, EpisodioResposta? Episodio);

internal sealed record AnotacaoResposta(
    Guid Id,
    TipoAnotacao Tipo,
    int Ciclo,
    string Texto,
    bool Spoiler,
    AncoraResposta? Ancora,
    VisibilidadeAnotacao Visibilidade,
    SeloAnotacao? Selo,
    DateTimeOffset CriadaEm,
    bool Editada)
{
    public static AnotacaoResposta De(AnotacaoVista v)
    {
        var a = v.Anotacao;
        return new(
            a.Id, a.Tipo, v.NumeroCiclo, a.Texto, a.Spoiler,
            a.Ancora is { } ancora
                ? new AncoraResposta(ancora.Modo, ancora.Valor, v.Episodio is { } e ? new EpisodioResposta(e.Temporada, e.Episodio) : null)
                : null,
            a.Visibilidade, v.Selo, a.CriadaEm, a.EditadaEm is not null);
    }
}

internal sealed record AnotacoesResposta(Guid RegistroId, ModoSpoiler ModoSpoiler, IReadOnlyList<AnotacaoResposta> Anotacoes)
{
    public static AnotacoesResposta De(AnotacoesDoRegistro l) =>
        new(l.RegistroId, l.ModoSpoiler, [.. l.Anotacoes.Select(AnotacaoResposta.De)]);
}
