using System.Security.Claims;
using Clio.Infrastructure.Autenticacao;
using Clio.Infrastructure.Contas;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Clio.Api.Endpoints;

/// <summary>
/// Configurações da conta (docs/03 §2.9, entrega 1.12): perfil básico, senha, e-mail, logins
/// vinculados, exportar dados e excluir a conta.
/// </summary>
internal static class MinhaContaEndpoints
{
    public static RouteGroupBuilder MapMinhaContaEndpoints(this RouteGroupBuilder v1)
    {
        var eu = v1.MapGroup("/eu").RequireAuthorization().WithTags("Conta");

        eu.MapGet("/conta", async Task<Results<Ok<ContaResposta>, UnauthorizedHttpResult>> (
            ClaimsPrincipal principal, ServicoConta servico, IValidadorTokenGoogle google, CancellationToken ct) =>
            UsuarioId(principal) is { } id && await servico.ObterAsync(id, ct) is { } conta
                ? TypedResults.Ok(ContaResposta.De(conta, google.Habilitado))
                : TypedResults.Unauthorized())
        .WithName("ObterConta")
        .WithSummary("E-mail, se tem senha, logins vinculados, nome e fuso horário.");

        eu.MapPut("/perfil", async Task<Results<Ok<ContaResposta>, ValidationProblem, UnauthorizedHttpResult>> (
            AtualizarPerfilRequisicao r, ClaimsPrincipal principal, ServicoConta servico, IValidadorTokenGoogle google, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } id)
            {
                return TypedResults.Unauthorized();
            }

            var resultado = await servico.AtualizarPerfilAsync(id, r.NomeExibicao, r.FusoHorario, ct);
            if (!resultado.Sucesso)
            {
                return Invalido(resultado);
            }

            return TypedResults.Ok(ContaResposta.De((await servico.ObterAsync(id, ct))!, google.Habilitado));
        })
        .WithName("AtualizarPerfil")
        .WithSummary("Nome de exibição e fuso horário (IANA, ex.: America/Sao_Paulo). Campo nulo fica como está.");

        eu.MapPut("/senha", async Task<Results<Ok<TokensResposta>, ValidationProblem, UnauthorizedHttpResult>> (
            DefinirSenhaRequisicao r, ClaimsPrincipal principal, ServicoConta servico, HttpContext http, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } id)
            {
                return TypedResults.Unauthorized();
            }

            var resultado = await servico.DefinirSenhaAsync(id, r.SenhaAtual, r.NovaSenha, UserAgent(http), ct);
            return resultado.Tokens is { } tokens ? TypedResults.Ok(TokensResposta.De(tokens)) : Invalido(resultado);
        })
        .WithName("DefinirSenha")
        .WithSummary("Troca a senha (exige a atual) ou cria uma (contas só com link ou Google). Encerra as outras sessões e devolve tokens novos.");

        eu.MapPost("/email", async Task<Results<Accepted, ValidationProblem, UnauthorizedHttpResult>> (
            TrocarEmailRequisicao r, ClaimsPrincipal principal, ServicoConta servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } id)
            {
                return TypedResults.Unauthorized();
            }

            var resultado = await servico.SolicitarTrocaEmailAsync(id, r.NovoEmail, r.Senha, ct);
            return resultado.Sucesso ? TypedResults.Accepted((string?)null) : Invalido(resultado);
        })
        .WithName("SolicitarTrocaEmail")
        .WithSummary("Envia um link de confirmação ao novo e-mail e um aviso ao atual. Exige a senha, se a conta tiver uma.");

        eu.MapPost("/logins/google", async Task<Results<Ok<ContaResposta>, ValidationProblem, UnauthorizedHttpResult>> (
            VincularGoogleRequisicao r, ClaimsPrincipal principal, ServicoConta servico, IValidadorTokenGoogle google, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } id)
            {
                return TypedResults.Unauthorized();
            }

            var resultado = await servico.VincularGoogleAsync(id, r.IdToken, ct);
            return resultado.Sucesso
                ? TypedResults.Ok(ContaResposta.De((await servico.ObterAsync(id, ct))!, google.Habilitado))
                : Invalido(resultado);
        })
        .WithName("VincularGoogle")
        .WithSummary("Vincula uma conta Google (pelo idToken do Google Identity Services).");

        eu.MapDelete("/logins/{provedor}", async Task<Results<Ok<ContaResposta>, NotFound, UnauthorizedHttpResult>> (
            string provedor, ClaimsPrincipal principal, ServicoConta servico, IValidadorTokenGoogle google, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } id)
            {
                return TypedResults.Unauthorized();
            }

            return await servico.DesvincularAsync(id, provedor, ct)
                ? TypedResults.Ok(ContaResposta.De((await servico.ObterAsync(id, ct))!, google.Habilitado))
                : TypedResults.NotFound();
        })
        .WithName("DesvincularLogin")
        .WithSummary("Desvincula um login externo. O acesso por link no e-mail continua valendo.");

        eu.MapPost("/exportacoes", async Task<Results<Accepted<ExportacaoResposta>, UnauthorizedHttpResult>> (
            ClaimsPrincipal principal, ServicoExportacao servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } id)
            {
                return TypedResults.Unauthorized();
            }

            var exportacao = await servico.PedirAsync(id, ct);
            return TypedResults.Accepted((string?)null, ExportacaoResposta.De(exportacao));
        })
        .WithName("PedirExportacao")
        .WithSummary("Pede o arquivo com todos os dados (ZIP com JSON e CSV). Fica pronto em segundo plano e chega um aviso por e-mail.");

        eu.MapGet("/exportacoes/ultima", async Task<Results<Ok<ExportacaoResposta>, NoContent, UnauthorizedHttpResult>> (
            ClaimsPrincipal principal, ServicoExportacao servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } id)
            {
                return TypedResults.Unauthorized();
            }

            return await servico.UltimaAsync(id, ct) is { } exportacao
                ? TypedResults.Ok(ExportacaoResposta.De(exportacao))
                : TypedResults.NoContent();
        })
        .WithName("ObterUltimaExportacao")
        .WithSummary("O pedido de exportação mais recente (204 se nunca houve).");

        eu.MapGet("/exportacoes/{id:guid}/arquivo", async Task<Results<FileContentHttpResult, NotFound, UnauthorizedHttpResult>> (
            Guid id, ClaimsPrincipal principal, ServicoExportacao servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            return await servico.ArquivoAsync(usuarioId, id, ct) is { } arquivo
                ? TypedResults.File(arquivo, "application/zip", "clio-meus-dados.zip")
                : TypedResults.NotFound();
        })
        .WithName("BaixarExportacao")
        .WithSummary("O ZIP da exportação, se for da conta, estiver pronto e não tiver expirado.");

        eu.MapPost("/exclusao", async Task<Results<Accepted<ExclusaoResposta>, ValidationProblem, UnauthorizedHttpResult>> (
            ExcluirContaRequisicao r, ClaimsPrincipal principal, ServicoExclusao servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } id)
            {
                return TypedResults.Unauthorized();
            }

            var resultado = await servico.PedirAsync(id, r.Senha, ct);
            return resultado.Sucesso
                ? TypedResults.Accepted((string?)null, new ExclusaoResposta(resultado.ConfirmacaoPorEmail))
                : TypedResults.ValidationProblem(resultado.Erros!, title: "Confira os dados informados.");
        })
        .WithName("ExcluirConta")
        .WithSummary("Exclui a conta. Com senha, a senha confirma: bloqueia e encerra as sessões na hora, e os dados são apagados em segundo plano, " +
            "com aviso por e-mail. Sem senha, só envia um link de confirmação ao e-mail da conta (confirmacaoPorEmail = true).");

        var auth = v1.MapGroup("/auth").WithTags("Autenticação").RequireRateLimiting(AutenticacaoEndpoints.PoliticaLimite);

        auth.MapPost("/email/confirmar", async Task<Results<NoContent, ProblemHttpResult>> (
            ConfirmarNovoEmailRequisicao r, ServicoConta servico, CancellationToken ct) =>
            await servico.ConfirmarTrocaEmailAsync(r.UsuarioId, r.NovoEmail, r.Token, ct) ? TypedResults.NoContent() : LinkInvalido())
        .WithName("ConfirmarNovoEmail")
        .WithSummary("Conclui a troca de e-mail pelo link enviado ao novo endereço.");

        auth.MapPost("/exclusao/confirmar", async Task<Results<NoContent, ProblemHttpResult>> (
            ConfirmarExclusaoRequisicao r, ServicoExclusao servico, CancellationToken ct) =>
            await servico.ConfirmarAsync(r.UsuarioId, r.Token, ct) ? TypedResults.NoContent() : LinkInvalido())
        .WithName("ConfirmarExclusao")
        .WithSummary("Conclui a exclusão pedida sem senha, pelo link enviado ao e-mail da conta.");

        return v1;
    }

    private static ProblemHttpResult LinkInvalido() => TypedResults.Problem(
        title: "Este link é inválido, expirou ou já foi usado.",
        statusCode: StatusCodes.Status400BadRequest,
        extensions: new Dictionary<string, object?> { ["codigo"] = "link_invalido" });

    private static ValidationProblem Invalido(ResultadoConta resultado) =>
        TypedResults.ValidationProblem(resultado.Erros ?? new Dictionary<string, string[]>(), title: "Confira os dados informados.");

    private static Guid? UsuarioId(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue("sub"), out var id) ? id : null;

    private static string? UserAgent(HttpContext http) => http.Request.Headers.UserAgent.ToString() is { Length: > 0 } ua ? ua : null;
}

internal sealed record ContaResposta(string Email, bool TemSenha, IReadOnlyList<string> Logins, bool GoogleDisponivel, string NomeExibicao, string FusoHorario)
{
    public static ContaResposta De(DadosConta c, bool googleDisponivel) =>
        new(c.Email, c.TemSenha, [.. c.Logins.Select(l => l.Provedor)], googleDisponivel, c.NomeExibicao, c.FusoHorario);
}

internal sealed record AtualizarPerfilRequisicao(string? NomeExibicao, string? FusoHorario);

internal sealed record DefinirSenhaRequisicao(string? SenhaAtual, string NovaSenha);

internal sealed record TrocarEmailRequisicao(string NovoEmail, string? Senha);

internal sealed record ConfirmarNovoEmailRequisicao(Guid UsuarioId, string NovoEmail, string Token);

internal sealed record VincularGoogleRequisicao(string IdToken);

internal sealed record ExcluirContaRequisicao(string? Senha);

internal sealed record ExclusaoResposta(bool ConfirmacaoPorEmail);

internal sealed record ConfirmarExclusaoRequisicao(Guid UsuarioId, string Token);

internal sealed record ExportacaoResposta(Guid Id, DateTimeOffset PedidaEm, bool Pronta, DateTimeOffset? ExpiraEm, int? Tamanho)
{
    public static ExportacaoResposta De(Exportacao e) => new(e.Id, e.PedidaEm, e.Pronta, e.ExpiraEm, e.Tamanho);
}
