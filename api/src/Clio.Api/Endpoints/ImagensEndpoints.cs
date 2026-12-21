using System.Security.Claims;
using Clio.Infrastructure.Imagens;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Clio.Api.Endpoints;

/// <summary>
/// Capas e avatares (docs/10 §3.6): o cliente pede um envio, manda o arquivo com PUT direto para
/// o armazenamento e confirma aqui com o ID do envio. A API confere a imagem e gera as variantes.
/// </summary>
internal static class ImagensEndpoints
{
    public static RouteGroupBuilder MapImagensEndpoints(this RouteGroupBuilder v1)
    {
        v1.MapPost("/imagens/envios", async Task<Results<Ok<EnvioImagemResposta>, ValidationProblem, UnauthorizedHttpResult>> (
            EnvioImagemRequisicao requisicao, ClaimsPrincipal principal, ServicoImagens servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            var (envio, erros) = await servico.PedirEnvioAsync(usuarioId, requisicao.Tipo, requisicao.Tamanho, ct);
            return envio is null
                ? TypedResults.ValidationProblem(erros!, title: "Confira a imagem.")
                : TypedResults.Ok(new EnvioImagemResposta(envio.Id, envio.Url.ToString(), "PUT", envio.Tipo, envio.ExpiraEm));
        })
        .RequireAuthorization()
        .ComIdempotencia()
        .WithTags("Imagens")
        .WithName("PedirEnvioImagem")
        .WithSummary("Autoriza o envio de uma imagem (JPEG, PNG ou WebP, até 5 MB). Envie o arquivo com PUT na url, " +
            "com o Content-Type informado, e confirme com o id em PUT /v1/obras/{id}/capa ou PUT /v1/eu/avatar.");

        v1.MapPut("/obras/{id:guid}/capa", async Task<Results<Ok<ImagemResposta>, ValidationProblem, NotFound, ProblemHttpResult, UnauthorizedHttpResult>> (
            Guid id, ImagemRequisicao requisicao, ClaimsPrincipal principal, ServicoImagens servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            if (requisicao.EnvioId is not { } envioId)
            {
                return EnvioObrigatorio();
            }

            return Responder(await servico.DefinirCapaAsync(id, usuarioId, envioId, ct));
        })
        .RequireAuthorization()
        .WithTags("Obras")
        .WithName("DefinirCapa")
        .WithSummary("Troca a capa de uma obra pendente cadastrada por quem pede. 403 com codigo capa_bloqueada nas demais.");

        v1.MapDelete("/obras/{id:guid}/capa", async Task<Results<NoContent, NotFound, ProblemHttpResult, UnauthorizedHttpResult>> (
            Guid id, ClaimsPrincipal principal, ServicoImagens servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            return await servico.DefinirCapaAsync(id, usuarioId, null, ct) switch
            {
                ResultadoImagem.NaoEncontrada => TypedResults.NotFound(),
                ResultadoImagem.Bloqueada => CapaBloqueada(),
                _ => TypedResults.NoContent(),
            };
        })
        .RequireAuthorization()
        .WithTags("Obras")
        .WithName("RemoverCapa")
        .WithSummary("Tira a capa de uma obra pendente cadastrada por quem pede.");

        v1.MapPut("/eu/avatar", async Task<Results<Ok<ImagemResposta>, ValidationProblem, NotFound, ProblemHttpResult, UnauthorizedHttpResult>> (
            ImagemRequisicao requisicao, ClaimsPrincipal principal, ServicoImagens servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            if (requisicao.EnvioId is not { } envioId)
            {
                return EnvioObrigatorio();
            }

            return Responder(await servico.DefinirAvatarAsync(usuarioId, envioId, ct));
        })
        .RequireAuthorization()
        .WithTags("Conta")
        .WithName("DefinirAvatar")
        .WithSummary("Troca o avatar da conta (recortado em quadrado).");

        v1.MapDelete("/eu/avatar", async Task<Results<NoContent, NotFound, UnauthorizedHttpResult>> (
            ClaimsPrincipal principal, ServicoImagens servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            return await servico.DefinirAvatarAsync(usuarioId, null, ct) is ResultadoImagem.NaoEncontrada
                ? TypedResults.NotFound()
                : TypedResults.NoContent();
        })
        .RequireAuthorization()
        .WithTags("Conta")
        .WithName("RemoverAvatar")
        .WithSummary("Tira o avatar da conta.");

        return v1;
    }

    private static Results<Ok<ImagemResposta>, ValidationProblem, NotFound, ProblemHttpResult, UnauthorizedHttpResult> Responder(
        ResultadoImagem resultado) => resultado switch
        {
            ResultadoImagem.Definida { Imagem: { } imagem } => TypedResults.Ok(ImagemResposta.De(imagem)!),
            ResultadoImagem.Invalida i => TypedResults.ValidationProblem(i.Erros, title: "Confira a imagem."),
            ResultadoImagem.Bloqueada => CapaBloqueada(),
            _ => TypedResults.NotFound(),
        };

    private static ValidationProblem EnvioObrigatorio() =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["envioId"] = ["Informe o envio da imagem."] });

    private static ProblemHttpResult CapaBloqueada() => TypedResults.Problem(
        title: "Só quem cadastrou pode trocar a capa, enquanto a obra aguarda validação.",
        statusCode: StatusCodes.Status403Forbidden,
        extensions: new Dictionary<string, object?> { ["codigo"] = "capa_bloqueada" });

    private static Guid? UsuarioId(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue("sub"), out var id) ? id : null;
}

internal sealed record EnvioImagemRequisicao(string? Tipo, long Tamanho);

internal sealed record EnvioImagemResposta(Guid Id, string Url, string Metodo, string Tipo, DateTimeOffset ExpiraEm);

internal sealed record ImagemRequisicao(Guid? EnvioId);

internal sealed record VarianteImagemResposta(int Largura, int Altura, string Url);

/// <summary>Imagem pronta: url é a variante do meio, para quem não usa srcset; variantes vão da menor para a maior.</summary>
internal sealed record ImagemResposta(string Url, IReadOnlyList<VarianteImagemResposta> Variantes)
{
    public static ImagemResposta? De(ImagemPublica? imagem) =>
        imagem is null
            ? null
            : new(
                imagem.Variantes[imagem.Variantes.Count / 2].Url,
                [.. imagem.Variantes.Select(v => new VarianteImagemResposta(v.Largura, v.Altura, v.Url))]);
}
