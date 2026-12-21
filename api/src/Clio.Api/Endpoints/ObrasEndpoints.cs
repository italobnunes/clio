using System.Security.Claims;
using Clio.Domain.Acervos;
using Clio.Domain.Obras;
using Clio.Infrastructure.Imagens;
using Clio.Infrastructure.Obras;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Clio.Api.Endpoints;

/// <summary>Catálogo de obras: cadastro manual, consulta e taxonomia (docs/04 §6).</summary>
internal static class ObrasEndpoints
{
    public static RouteGroupBuilder MapObrasEndpoints(this RouteGroupBuilder v1)
    {
        v1.MapGet("/generos", async (ServicoObras servico, CancellationToken ct) =>
            TypedResults.Ok((await servico.ListarGenerosAsync(ct)).Select(g => new GeneroResposta(g.Slug, g.Nome)).ToList()))
            .RequireAuthorization()
            .WithTags("Obras")
            .WithName("ListarGeneros");

        var obras = v1.MapGroup("/obras").RequireAuthorization().WithTags("Obras");

        obras.MapPost("", async Task<Results<Created<ObraDetalheResposta>, ValidationProblem, ProblemHttpResult, UnauthorizedHttpResult>> (
            CadastroObraRequisicao requisicao, ClaimsPrincipal principal, ServicoObras servico, UrlsImagem urls, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            var resultado = await servico.CadastrarAsync(requisicao.ParaDominio(), requisicao.IgnorarSemelhantes, usuarioId, ct);
            return resultado switch
            {
                ResultadoCadastroObra.Criada c => TypedResults.Created($"/v1/obras/{c.Obra.Id}", ObraDetalheResposta.De(c.Obra, usuarioId, urls)),
                ResultadoCadastroObra.Invalida i => TypedResults.ValidationProblem(i.Erros, title: "Confira os dados da obra."),
                ResultadoCadastroObra.Duplicada d => TypedResults.Problem(
                    title: "Esta obra já está cadastrada: o ISBN informado pertence a outra obra.",
                    statusCode: StatusCodes.Status409Conflict,
                    extensions: new Dictionary<string, object?>
                    {
                        ["codigo"] = "obra_duplicada",
                        ["obras"] = d.Existente is null ? Array.Empty<ObraResumoResposta>() : new[] { ObraResumoResposta.De(d.Existente, urls) },
                    }),
                ResultadoCadastroObra.Semelhantes s => TypedResults.Problem(
                    title: "Encontramos obras parecidas. Confira se não é uma delas.",
                    statusCode: StatusCodes.Status409Conflict,
                    extensions: new Dictionary<string, object?>
                    {
                        ["codigo"] = "obras_semelhantes",
                        ["obras"] = s.Obras.Select(o => ObraResumoResposta.De(o, urls)).ToArray(),
                    }),
                _ => throw new InvalidOperationException("Resultado de cadastro desconhecido."),
            };
        })
        .ComIdempotencia()
        .WithName("CadastrarObra")
        .WithSummary("Cadastra uma obra manualmente. 409 com codigo obra_duplicada (mesmo ISBN) ou obras_semelhantes (título e ano parecidos; reenvie com ignorarSemelhantes).");

        obras.MapPost("/importar", async Task<Results<Created<ObraDetalheResposta>, Ok<ObraDetalheResposta>, NotFound, ProblemHttpResult, UnauthorizedHttpResult>> (
            ImportacaoObraRequisicao requisicao, ClaimsPrincipal principal, ServicoObras servico, UrlsImagem urls, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            return await servico.ImportarAsync(requisicao.Fonte, requisicao.IdExterno?.Trim() ?? "", usuarioId, ct) switch
            {
                ResultadoImportacao.Criada c => TypedResults.Created($"/v1/obras/{c.Obra.Id}", ObraDetalheResposta.De(c.Obra, usuarioId, urls)),
                ResultadoImportacao.Existente e => TypedResults.Ok(ObraDetalheResposta.De(e.Obra, usuarioId, urls)),
                ResultadoImportacao.NaoEncontrada => TypedResults.NotFound(),
                ResultadoImportacao.Incompleta i => TypedResults.Problem(
                    title: "A fonte não tem dados suficientes desta obra. Cadastre à mão.",
                    statusCode: StatusCodes.Status422UnprocessableEntity,
                    extensions: new Dictionary<string, object?> { ["codigo"] = "dados_incompletos", ["errors"] = i.Erros }),
                _ => TypedResults.Problem(
                    title: "O catálogo externo não respondeu. Tente de novo ou cadastre à mão.",
                    statusCode: StatusCodes.Status503ServiceUnavailable,
                    extensions: new Dictionary<string, object?> { ["codigo"] = "catalogo_indisponivel" }),
            };
        })
        .ComIdempotencia()
        .WithName("ImportarObra")
        .WithSummary("Grava no catálogo uma obra de um resultado externo da busca (fonte e idExterno). 201 se criou; 200 se já existia. " +
            "422 dados_incompletos (cadastre à mão) e 503 catalogo_indisponivel.");

        obras.MapGet("/{id:guid}", async Task<Results<Ok<ObraDetalheResposta>, NotFound, UnauthorizedHttpResult>> (
            Guid id, ClaimsPrincipal principal, ServicoObras servico, UrlsImagem urls, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            var obra = await servico.ObterAsync(id, usuarioId, ct);
            return obra is null ? TypedResults.NotFound() : TypedResults.Ok(ObraDetalheResposta.De(obra, usuarioId, urls));
        })
        .WithName("ObterObra")
        .WithSummary("Obra visível para quem pede: validada, ou pendente cadastrada pela própria pessoa.");

        return v1;
    }

    private static Guid? UsuarioId(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue("sub"), out var id) ? id : null;
}

internal sealed record TemporadaRequisicao(int Numero, int TotalEpisodios, string? Titulo, int? DuracaoMediaEpisodioMin);

internal sealed record CreditoRequisicao(string? Nome, PapelCredito Papel);

internal sealed record CadastroObraRequisicao(
    TipoObra Tipo,
    string? Titulo,
    string? TituloOriginal,
    int? Ano,
    string? Sinopse,
    int? TotalPaginas,
    int? DuracaoMin,
    SituacaoPublicacao? SituacaoPublicacao,
    IReadOnlyList<TemporadaRequisicao>? Temporadas,
    IReadOnlyList<CreditoRequisicao>? Creditos,
    IReadOnlyList<string>? Generos,
    string? Isbn,
    bool IgnorarSemelhantes = false)
{
    public NovaObra ParaDominio() => new(
        Tipo, Titulo, TituloOriginal, Ano, Sinopse, TotalPaginas, DuracaoMin, SituacaoPublicacao,
        Temporadas?.Select(t => new NovaTemporada(t.Numero, t.TotalEpisodios, t.Titulo, t.DuracaoMediaEpisodioMin)).ToList(),
        Creditos?.Select(c => new NovoCredito(c.Nome, c.Papel)).ToList(),
        Generos,
        Isbn);
}

internal sealed record ImportacaoObraRequisicao(FonteExterna Fonte, string? IdExterno);

internal sealed record GeneroResposta(string Slug, string Nome);

internal sealed record ObraResumoResposta(
    Guid Id, TipoObra Tipo, string Titulo, string? TituloOriginal, int? Ano, StatusValidacao StatusValidacao, string? CreditoPrincipal, ImagemResposta? Capa)
{
    public static ObraResumoResposta De(ObraResumo o, UrlsImagem urls) =>
        new(o.Id, o.Tipo, o.Titulo, o.TituloOriginal, o.Ano, o.StatusValidacao, o.CreditoPrincipal, ImagemResposta.De(urls.Capa(o.Id, o.CapaVersao, o.CapaOrigem)));
}

internal sealed record TemporadaResposta(int Numero, string? Titulo, int TotalEpisodios, int? DuracaoMediaEpisodioMin);

internal sealed record CreditoResposta(Guid PessoaId, string Nome, PapelCredito Papel);

internal sealed record IdExternoResposta(FonteExterna Fonte, string Valor);

internal sealed record ObraDetalheResposta(
    Guid Id,
    TipoObra Tipo,
    string Titulo,
    string? TituloOriginal,
    int? Ano,
    string? Sinopse,
    int? TotalPaginas,
    int? DuracaoMin,
    SituacaoPublicacao? SituacaoPublicacao,
    StatusValidacao StatusValidacao,
    bool CriadaPorMim,
    IReadOnlyList<TemporadaResposta> Temporadas,
    int TotalEpisodios,
    IReadOnlyList<CreditoResposta> Creditos,
    IReadOnlyList<GeneroResposta> Generos,
    IReadOnlyList<IdExternoResposta> IdsExternos,
    ImagemResposta? Capa,
    bool PodeEditarCapa)
{
    public static ObraDetalheResposta De(Obra o, Guid usuarioId, UrlsImagem urls) => new(
        o.Id, o.Tipo, o.Titulo, o.TituloOriginal, o.Ano, o.Sinopse, o.TotalPaginas, o.DuracaoMin, o.SituacaoPublicacao,
        o.StatusValidacao,
        o.CriadaPor == usuarioId,
        [.. o.Temporadas.OrderBy(t => t.Numero).Select(t => new TemporadaResposta(t.Numero, t.Titulo, t.TotalEpisodios, t.DuracaoMediaEpisodioMin))],
        o.TotalEpisodios,
        [.. o.Creditos.OrderBy(c => c.Ordem).Select(c => new CreditoResposta(c.PessoaId, c.Pessoa.Nome, c.Papel))],
        [.. o.Generos.OrderBy(g => g.Nome).Select(g => new GeneroResposta(g.Slug, g.Nome))],
        [.. o.IdsExternos.Select(i => new IdExternoResposta(i.Fonte, i.Valor))],
        ImagemResposta.De(urls.Capa(o.Id, o.CapaVersao, o.CapaOrigem)),
        o.PodeEditarCapa(usuarioId));
}
