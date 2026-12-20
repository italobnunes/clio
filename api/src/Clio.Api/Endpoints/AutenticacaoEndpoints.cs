using System.Security.Claims;
using Clio.Infrastructure.Autenticacao;
using Clio.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Clio.Api.Endpoints;

internal static class AutenticacaoEndpoints
{
    public const string PoliticaLimite = "autenticacao";

    public static RouteGroupBuilder MapAutenticacaoEndpoints(this RouteGroupBuilder v1)
    {
        var auth = v1.MapGroup("/auth").WithTags("Autenticação");
        var limitado = auth.MapGroup("").RequireRateLimiting(PoliticaLimite);

        limitado.MapPost("/cadastro", async (CadastroRequisicao r, ServicoAutenticacao s, CancellationToken ct) =>
            Resposta(await s.CadastrarAsync(new DadosCadastro(r.Email, r.Senha, r.NomeExibicao, r.DeclaraMaiorDe16, r.AceitaTermos), ct), aceito: true))
            .WithName("Cadastrar")
            .WithSummary("Cria a conta e envia o e-mail de confirmação. Responde 202 também se o e-mail já tiver conta.");

        limitado.MapPost("/confirmar-email", async (TokenDeLinkRequisicao r, ServicoAutenticacao s, HttpContext http, CancellationToken ct) =>
            Resposta(await s.ConfirmarEmailAsync(r.UsuarioId, r.Token, UserAgent(http), ct)))
            .WithName("ConfirmarEmail")
            .WithSummary("Confirma o e-mail e abre a sessão. Link de uso único.");

        limitado.MapPost("/confirmar-email/reenviar", async (EmailRequisicao r, ServicoAutenticacao s, CancellationToken ct) =>
        {
            await s.ReenviarConfirmacaoAsync(r.Email, ct);
            return TypedResults.Accepted((string?)null);
        }).WithName("ReenviarConfirmacao");

        limitado.MapPost("/entrar", async (EntrarRequisicao r, ServicoAutenticacao s, HttpContext http, CancellationToken ct) =>
            Resposta(await s.EntrarAsync(r.Email, r.Senha, UserAgent(http), ct)))
            .WithName("Entrar");

        limitado.MapPost("/link", async (EmailRequisicao r, ServicoAutenticacao s, CancellationToken ct) =>
        {
            await s.SolicitarLinkAsync(r.Email, ct);
            return TypedResults.Accepted((string?)null);
        }).WithName("SolicitarLinkDeAcesso")
          .WithSummary("Envia um link de acesso de uso único, se o e-mail tiver conta. Sempre responde 202.");

        limitado.MapPost("/link/entrar", async (TokenDeLinkRequisicao r, ServicoAutenticacao s, HttpContext http, CancellationToken ct) =>
            Resposta(await s.EntrarComLinkAsync(r.UsuarioId, r.Token, UserAgent(http), ct)))
            .WithName("EntrarComLink");

        limitado.MapPost("/senha/esqueci", async (EmailRequisicao r, ServicoAutenticacao s, CancellationToken ct) =>
        {
            await s.SolicitarRedefinicaoSenhaAsync(r.Email, ct);
            return TypedResults.Accepted((string?)null);
        }).WithName("EsqueciSenha");

        limitado.MapPost("/senha/redefinir", async (RedefinirSenhaRequisicao r, ServicoAutenticacao s, CancellationToken ct) =>
            Resposta(await s.RedefinirSenhaAsync(r.UsuarioId, r.Token, r.NovaSenha, ct)))
            .WithName("RedefinirSenha")
            .WithSummary("Troca a senha e encerra todas as sessões abertas.");

        limitado.MapPost("/google", async (GoogleRequisicao r, ServicoAutenticacao s, HttpContext http, CancellationToken ct) =>
            Resposta(await s.EntrarComGoogleAsync(new DadosLoginGoogle(r.IdToken, r.DeclaraMaiorDe16, r.AceitaTermos), UserAgent(http), ct)))
            .WithName("EntrarComGoogle");

        auth.MapGet("/provedores", (IValidadorTokenGoogle google) =>
            TypedResults.Ok(new ProvedoresResposta(google.Habilitado)))
            .WithName("ProvedoresDeLogin");

        // Renovação e saída: sem o limite de tentativas (são chamadas frequentes e não revelam nada).
        auth.MapPost("/renovar", async Task<Results<Ok<TokensResposta>, ProblemHttpResult>> (
            RenovarRequisicao r, ServicoTokens tokens, HttpContext http, CancellationToken ct) =>
        {
            var par = await tokens.RenovarAsync(r.TokenRenovacao, UserAgent(http), ct);
            return par is null
                ? Problema(StatusCodes.Status401Unauthorized, "sessao_expirada", "Sua sessão expirou. Entre novamente.")
                : TypedResults.Ok(TokensResposta.De(par));
        }).WithName("RenovarSessao");

        auth.MapPost("/sair", async (RenovarRequisicao r, ServicoTokens tokens, CancellationToken ct) =>
        {
            await tokens.SairAsync(r.TokenRenovacao, ct);
            return TypedResults.NoContent();
        }).WithName("Sair");

        v1.MapGet("/eu", async Task<Results<Ok<EuResposta>, UnauthorizedHttpResult>> (
            ClaimsPrincipal principal, ClioDbContext db, CancellationToken ct) =>
        {
            if (!Guid.TryParse(principal.FindFirstValue("sub"), out var id))
            {
                return TypedResults.Unauthorized();
            }

            var eu = await db.Perfis
                .Where(p => p.UsuarioId == id)
                .Join(db.Users, p => p.UsuarioId, u => u.Id, (p, u) => new EuResposta(u.Id, u.Email!, p.NomeExibicao, p.FusoHorario))
                .SingleOrDefaultAsync(ct);

            return eu is null ? TypedResults.Unauthorized() : TypedResults.Ok(eu);
        })
        .RequireAuthorization()
        .WithTags("Conta")
        .WithName("ObterEu")
        .WithSummary("Dados da conta autenticada.");

        return v1;
    }

    private static Results<Ok<TokensResposta>, Accepted, NoContent, ValidationProblem, ProblemHttpResult> Resposta(
        ResultadoAutenticacao resultado, bool aceito = false)
    {
        if (resultado.Sucesso)
        {
            if (resultado.Tokens is { } par) return TypedResults.Ok(TokensResposta.De(par));
            return aceito ? TypedResults.Accepted((string?)null) : TypedResults.NoContent();
        }

        return resultado.Falha switch
        {
            FalhaAutenticacao.DadosInvalidos => TypedResults.ValidationProblem(
                resultado.Erros ?? new Dictionary<string, string[]>(), title: "Confira os dados informados."),
            FalhaAutenticacao.CredenciaisInvalidas => Problema(StatusCodes.Status401Unauthorized, "credenciais_invalidas", "E-mail ou senha incorretos."),
            FalhaAutenticacao.EmailNaoConfirmado => Problema(StatusCodes.Status403Forbidden, "email_nao_confirmado",
                "Confirme seu e-mail para entrar. Enviamos um novo link para a sua caixa de entrada."),
            FalhaAutenticacao.ContaBloqueada => Problema(StatusCodes.Status403Forbidden, "conta_bloqueada",
                "Muitas tentativas sem sucesso. Tente de novo em alguns minutos ou redefina sua senha."),
            FalhaAutenticacao.LinkInvalido => Problema(StatusCodes.Status400BadRequest, "link_invalido", "Este link é inválido, expirou ou já foi usado."),
            FalhaAutenticacao.TermosNecessarios => Problema(StatusCodes.Status422UnprocessableEntity, "termos_necessarios",
                "Para criar sua conta, confirme que tem 16 anos ou mais e aceite os termos."),
            FalhaAutenticacao.LoginExternoIndisponivel => Problema(StatusCodes.Status503ServiceUnavailable, "login_externo_indisponivel",
                "Este método de login não está disponível no momento."),
            _ => throw new InvalidOperationException($"Falha não mapeada: {resultado.Falha}"),
        };
    }

    private static ProblemHttpResult Problema(int status, string codigo, string mensagem) =>
        TypedResults.Problem(
            title: mensagem,
            statusCode: status,
            extensions: new Dictionary<string, object?> { ["codigo"] = codigo });

    private static string? UserAgent(HttpContext http) => http.Request.Headers.UserAgent.ToString() is { Length: > 0 } ua ? ua : null;
}

internal sealed record CadastroRequisicao(string Email, string Senha, string NomeExibicao, bool DeclaraMaiorDe16, bool AceitaTermos);
internal sealed record EntrarRequisicao(string Email, string Senha);
internal sealed record EmailRequisicao(string Email);
internal sealed record TokenDeLinkRequisicao(Guid UsuarioId, string Token);
internal sealed record RedefinirSenhaRequisicao(Guid UsuarioId, string Token, string NovaSenha);
internal sealed record GoogleRequisicao(string IdToken, bool DeclaraMaiorDe16, bool AceitaTermos);
internal sealed record RenovarRequisicao(string TokenRenovacao);
internal sealed record ProvedoresResposta(bool Google);
internal sealed record EuResposta(Guid Id, string Email, string NomeExibicao, string FusoHorario);

internal sealed record TokensResposta(string TokenAcesso, DateTimeOffset AcessoExpiraEm, string TokenRenovacao, DateTimeOffset RenovacaoExpiraEm)
{
    public static TokensResposta De(ParDeTokens p) => new(p.TokenAcesso, p.AcessoExpiraEm, p.TokenRenovacao, p.RenovacaoExpiraEm);
}
