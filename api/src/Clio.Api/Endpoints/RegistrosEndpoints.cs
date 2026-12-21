using System.Security.Claims;
using Clio.Domain.Biblioteca;
using Clio.Infrastructure.Biblioteca;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Clio.Api.Endpoints;

/// <summary>Biblioteca de cada pessoa: registro, status e ciclos de uma obra (docs/04 §1).</summary>
internal static class RegistrosEndpoints
{
    public static RouteGroupBuilder MapRegistrosEndpoints(this RouteGroupBuilder v1)
    {
        v1.MapGet("/obras/{obraId:guid}/registro", async Task<Results<Ok<RegistroResposta>, NotFound, UnauthorizedHttpResult>> (
            Guid obraId, ClaimsPrincipal principal, ServicoRegistros servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            var registro = await servico.ObterPorObraAsync(obraId, usuarioId, ct);
            return registro is null ? TypedResults.NotFound() : TypedResults.Ok(RegistroResposta.De(registro));
        })
        .RequireAuthorization()
        .WithTags("Biblioteca")
        .WithName("ObterRegistroDaObra")
        .WithSummary("O registro da pessoa para a obra. 404 se a obra não está na biblioteca dela.");

        var registros = v1.MapGroup("/registros").RequireAuthorization().WithTags("Biblioteca");

        registros.MapPost("", async Task<Results<Created<RegistroResposta>, ValidationProblem, ProblemHttpResult, NotFound, UnauthorizedHttpResult>> (
            NovoRegistroRequisicao requisicao, ClaimsPrincipal principal, ServicoRegistros servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            if (Data(requisicao.Data) is { Erro: { } erro })
            {
                return erro;
            }

            var resultado = await servico.CriarAsync(requisicao.ObraId, requisicao.Status, Data(requisicao.Data).Valor, usuarioId, ct);
            return resultado switch
            {
                ResultadoRegistro.Ok ok => TypedResults.Created($"/v1/registros/{ok.Registro.Id}", RegistroResposta.De(ok.Registro)),
                ResultadoRegistro.NaoEncontrado => TypedResults.NotFound(),
                ResultadoRegistro.JaExiste j => TypedResults.Problem(
                    title: "Esta obra já está na sua biblioteca.",
                    statusCode: StatusCodes.Status409Conflict,
                    extensions: new Dictionary<string, object?> { ["codigo"] = "registro_existente", ["registroId"] = j.RegistroId }),
                ResultadoRegistro.Recusado { Falha: FalhaRegistro.DadoInvalido d } => Invalido(d),
            ResultadoRegistro.Recusado { Falha: FalhaRegistro.TransicaoInvalida t } => Transicao(t),
                _ => throw new InvalidOperationException("Resultado de registro desconhecido."),
            };
        })
        .ComIdempotencia()
        .WithName("CriarRegistro")
        .WithSummary("Põe uma obra na biblioteca como desejado, em curso ou concluído (com data aproximada). 409 registro_existente se já estiver.");

        registros.MapPost("/{id:guid}/transicoes", async Task<Results<Ok<RegistroResposta>, ValidationProblem, ProblemHttpResult, NotFound, UnauthorizedHttpResult>> (
            Guid id, TransicaoRequisicao requisicao, ClaimsPrincipal principal, ServicoRegistros servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            if (Data(requisicao.Data) is { Erro: { } erro })
            {
                return erro;
            }

            return Responder(await servico.MudarStatusAsync(id, requisicao.Para, Data(requisicao.Data).Valor, requisicao.Motivo, usuarioId, ct));
        })
        .ComIdempotencia()
        .WithName("MudarStatusRegistro")
        .WithSummary("Muda o status do ciclo atual (começar, pausar, retomar, concluir, abandonar). 409 transicao_invalida fora de docs/04 §1.3.");

        registros.MapPost("/{id:guid}/ciclos", async Task<Results<Created<RegistroResposta>, ValidationProblem, ProblemHttpResult, NotFound, UnauthorizedHttpResult>> (
            Guid id, NovoCicloRequisicao requisicao, ClaimsPrincipal principal, ServicoRegistros servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            if (Data(requisicao.Data) is { Erro: { } erro })
            {
                return erro;
            }

            return await servico.ConsumirDeNovoAsync(id, Data(requisicao.Data).Valor, usuarioId, ct) switch
            {
                ResultadoRegistro.Ok ok => TypedResults.Created($"/v1/registros/{ok.Registro.Id}", RegistroResposta.De(ok.Registro)),
                ResultadoRegistro.NaoEncontrado => TypedResults.NotFound(),
                ResultadoRegistro.Recusado { Falha: FalhaRegistro.DadoInvalido d } => Invalido(d),
            ResultadoRegistro.Recusado { Falha: FalhaRegistro.TransicaoInvalida t } => Transicao(t),
                _ => throw new InvalidOperationException("Resultado de registro desconhecido."),
            };
        })
        .ComIdempotencia()
        .WithName("ConsumirDeNovo")
        .WithSummary("Ler ou assistir de novo: abre um novo ciclo em curso numa obra concluída, sem mexer nos anteriores.");

        registros.MapDelete("/{id:guid}", async Task<Results<NoContent, NotFound, UnauthorizedHttpResult>> (
            Guid id, ClaimsPrincipal principal, ServicoRegistros servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            return await servico.RemoverAsync(id, usuarioId, ct) ? TypedResults.NoContent() : TypedResults.NotFound();
        })
        .ComIdempotencia()
        .WithName("RemoverRegistro")
        .WithSummary("Tira a obra da biblioteca, com todos os ciclos e o histórico.");

        return v1;
    }

    private static Results<Ok<RegistroResposta>, ValidationProblem, ProblemHttpResult, NotFound, UnauthorizedHttpResult> Responder(ResultadoRegistro resultado) =>
        resultado switch
        {
            ResultadoRegistro.Ok ok => TypedResults.Ok(RegistroResposta.De(ok.Registro)),
            ResultadoRegistro.NaoEncontrado => TypedResults.NotFound(),
            ResultadoRegistro.Recusado { Falha: FalhaRegistro.DadoInvalido d } => Invalido(d),
            ResultadoRegistro.Recusado { Falha: FalhaRegistro.TransicaoInvalida t } => Transicao(t),
            _ => throw new InvalidOperationException("Resultado de registro desconhecido."),
        };

    private static ValidationProblem Invalido(FalhaRegistro.DadoInvalido d) => TypedResults.ValidationProblem(
        new Dictionary<string, string[]> { [d.Campo] = [d.Mensagem] }, title: "Confira os dados.");

    private static ProblemHttpResult Transicao(FalhaRegistro.TransicaoInvalida t) => TypedResults.Problem(
        title: "Essa mudança de status não é possível a partir do status atual.",
        statusCode: StatusCodes.Status409Conflict,
        extensions: new Dictionary<string, object?>
        {
            ["codigo"] = "transicao_invalida",
            ["de"] = t.De is { } de ? CodigoEnum.Escrever(de) : null,
            ["para"] = CodigoEnum.Escrever(t.Para),
        });

    private static (DataAproximada? Valor, ValidationProblem? Erro) Data(DataRequisicao? data)
    {
        if (data is null)
        {
            return (null, null);
        }

        if (!DateOnly.TryParseExact(data.Valor, "yyyy-MM-dd", out var dia))
        {
            return (null, TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["data"] = ["Use o formato AAAA-MM-DD (com mês ou ano, o resto é ignorado)."] },
                title: "Confira os dados."));
        }

        return (new DataAproximada(dia, data.Precisao), null);
    }

    private static Guid? UsuarioId(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue("sub"), out var id) ? id : null;
}

/// <summary>Data com precisão: <c>{ "valor": "2019-01-01", "precisao": "ano" }</c> é "em 2019".</summary>
internal sealed record DataRequisicao(string Valor, PrecisaoData Precisao = PrecisaoData.Dia);

internal sealed record NovoRegistroRequisicao(Guid ObraId, StatusRegistro Status, DataRequisicao? Data);

internal sealed record TransicaoRequisicao(StatusRegistro Para, DataRequisicao? Data, string? Motivo);

internal sealed record NovoCicloRequisicao(DataRequisicao? Data);

internal sealed record DataResposta(DateOnly Valor, PrecisaoData Precisao)
{
    public static DataResposta? De(DataAproximada? data) => data is { } d ? new(d.Data, d.Precisao) : null;
}

internal sealed record CicloResposta(
    Guid Id, int Numero, StatusRegistro Status, DataResposta? Inicio, DataResposta? Fim, string? MotivoAbandono);

internal sealed record EventoStatusResposta(StatusRegistro? De, StatusRegistro Para, DateTimeOffset Em, int Ciclo);

internal sealed record RegistroResposta(
    Guid Id,
    Guid ObraId,
    StatusRegistro Status,
    DateTimeOffset CriadoEm,
    DateTimeOffset AtualizadoEm,
    IReadOnlyList<StatusRegistro> TransicoesPermitidas,
    bool PodeConsumirDeNovo,
    IReadOnlyList<CicloResposta> Ciclos,
    IReadOnlyList<EventoStatusResposta> Eventos)
{
    /// <summary>Ciclos do mais recente para o mais antigo; os anteriores ao atual estão concluídos.</summary>
    public static RegistroResposta De(Registro r)
    {
        var atual = r.CicloAtual.Numero;
        var numeros = r.Ciclos.ToDictionary(c => c.Id, c => c.Numero);
        return new(
            r.Id, r.ObraId, r.Status, r.CriadoEm, r.AtualizadoEm,
            r.TransicoesPermitidas, r.PodeConsumirDeNovo,
            [.. r.Ciclos.OrderByDescending(c => c.Numero).Select(c => new CicloResposta(
                c.Id, c.Numero, c.Numero == atual ? r.Status : StatusRegistro.Concluido,
                DataResposta.De(c.Inicio), DataResposta.De(c.Fim), c.MotivoAbandono))],
            [.. r.Eventos.OrderByDescending(e => e.Em).ThenByDescending(e => e.Id)
                .Select(e => new EventoStatusResposta(e.De, e.Para, e.Em, numeros[e.CicloId]))]);
    }
}
