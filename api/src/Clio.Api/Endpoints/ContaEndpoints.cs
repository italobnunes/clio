using System.Security.Claims;
using Clio.Domain.Contas;
using Clio.Infrastructure.Imagens;
using Clio.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Clio.Api.Endpoints;

/// <summary>Dados e preferências da conta autenticada (`/v1/eu`).</summary>
internal static class ContaEndpoints
{
    public static RouteGroupBuilder MapContaEndpoints(this RouteGroupBuilder v1)
    {
        var eu = v1.MapGroup("/eu").RequireAuthorization().WithTags("Conta");

        eu.MapGet("", async Task<Results<Ok<EuResposta>, UnauthorizedHttpResult>> (
            ClaimsPrincipal principal, ClioDbContext db, UrlsImagem urls, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } id)
            {
                return TypedResults.Unauthorized();
            }

            var linha = await db.Perfis
                .Where(p => p.UsuarioId == id)
                .Join(db.Users, p => p.UsuarioId, u => u.Id, (p, u) => new { u.Id, u.Email, p.NomeExibicao, p.FusoHorario, p.AvatarVersao, p.OnboardingConcluidoEm })
                .SingleOrDefaultAsync(ct);

            return linha is null
                ? TypedResults.Unauthorized()
                : TypedResults.Ok(new EuResposta(
                    linha.Id, linha.Email!, linha.NomeExibicao, linha.FusoHorario, ImagemResposta.De(urls.Avatar(linha.Id, linha.AvatarVersao)),
                    linha.OnboardingConcluidoEm is null));
        })
        .WithName("ObterEu")
        .WithSummary("Dados da conta autenticada.");

        eu.MapPost("/onboarding/concluir", async Task<Results<NoContent, UnauthorizedHttpResult>> (
            ClaimsPrincipal principal, ClioDbContext db, TimeProvider relogio, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } id || await db.Perfis.SingleOrDefaultAsync(p => p.UsuarioId == id, ct) is not { } perfil)
            {
                return TypedResults.Unauthorized();
            }

            perfil.ConcluirOnboarding(relogio.GetUtcNow());
            await db.SaveChangesAsync(ct);
            return TypedResults.NoContent();
        })
        .WithName("ConcluirOnboarding")
        .WithSummary("Marca as boas-vindas como feitas (ou puladas); a conta deixa de ser levada a elas.");

        eu.MapGet("/preferencias", async Task<Results<Ok<PreferenciasResposta>, UnauthorizedHttpResult>> (
            ClaimsPrincipal principal, ClioDbContext db, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } id)
            {
                return TypedResults.Unauthorized();
            }

            var preferencias = await db.Preferencias.AsNoTracking().SingleOrDefaultAsync(p => p.UsuarioId == id, ct)
                ?? Preferencias.Padrao(id);
            return TypedResults.Ok(PreferenciasResposta.De(preferencias));
        })
        .WithName("ObterPreferencias");

        eu.MapPut("/preferencias", async Task<Results<Ok<PreferenciasResposta>, UnauthorizedHttpResult, ValidationProblem>> (
            AlterarPreferenciasRequisicao requisicao, ClaimsPrincipal principal, ClioDbContext db, TimeProvider relogio, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } id)
            {
                return TypedResults.Unauthorized();
            }

            if (requisicao.Tema is { } tema && !Enum.IsDefined(tema))
            {
                return TypedResults.ValidationProblem(
                    new Dictionary<string, string[]> { ["tema"] = ["Tema inválido."] },
                    title: "Confira os dados informados.");
            }

            if (requisicao.ModoSpoiler is { } modo && !Enum.IsDefined(modo))
            {
                return TypedResults.ValidationProblem(
                    new Dictionary<string, string[]> { ["modoSpoiler"] = ["Modo de spoiler inválido."] },
                    title: "Confira os dados informados.");
            }

            var preferencias = await db.Preferencias.SingleOrDefaultAsync(p => p.UsuarioId == id, ct);
            if (preferencias is null)
            {
                preferencias = Preferencias.Padrao(id);
                db.Preferencias.Add(preferencias);
            }

            if (requisicao.Tema is { } novoTema)
            {
                preferencias.DefinirTema(novoTema, relogio.GetUtcNow());
            }

            if (requisicao.ModoSpoiler is { } novoModo)
            {
                preferencias.DefinirModoSpoiler(novoModo, relogio.GetUtcNow());
            }
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(PreferenciasResposta.De(preferencias));
        })
        .WithName("AlterarPreferencias")
        .WithSummary("Altera as preferências da conta. Campos ausentes ficam como estão.");

        return v1;
    }

    private static Guid? UsuarioId(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue("sub"), out var id) ? id : null;
}

/// <summary><c>onboardingPendente</c>: conta nova que ainda não passou pelas boas-vindas (docs/03 §2.10).</summary>
internal sealed record EuResposta(Guid Id, string Email, string NomeExibicao, string FusoHorario, ImagemResposta? Avatar, bool OnboardingPendente);

internal sealed record PreferenciasResposta(Tema Tema, ModoSpoiler ModoSpoiler)
{
    public static PreferenciasResposta De(Preferencias p) => new(p.Tema, p.ModoSpoiler);
}

internal sealed record AlterarPreferenciasRequisicao(Tema? Tema, ModoSpoiler? ModoSpoiler);
