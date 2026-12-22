using Clio.Domain.Acervos;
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
            return registro is null ? TypedResults.NotFound() : TypedResults.Ok(RegistroResposta.De(registro.Registro, registro.Obra));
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
                ResultadoRegistro.Ok ok => TypedResults.Created($"/v1/registros/{ok.Registro.Id}", RegistroResposta.De(ok.Registro, ok.Obra)),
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
                ResultadoRegistro.Ok ok => TypedResults.Created($"/v1/registros/{ok.Registro.Id}", RegistroResposta.De(ok.Registro, ok.Obra)),
                ResultadoRegistro.NaoEncontrado => TypedResults.NotFound(),
                ResultadoRegistro.Recusado { Falha: FalhaRegistro.DadoInvalido d } => Invalido(d),
            ResultadoRegistro.Recusado { Falha: FalhaRegistro.TransicaoInvalida t } => Transicao(t),
                _ => throw new InvalidOperationException("Resultado de registro desconhecido."),
            };
        })
        .ComIdempotencia()
        .WithName("ConsumirDeNovo")
        .WithSummary("Ler ou assistir de novo: abre um novo ciclo em curso numa obra concluída, sem mexer nos anteriores.");

        registros.MapPost("/{id:guid}/progresso", async Task<Results<Ok<RegistroResposta>, ValidationProblem, ProblemHttpResult, NotFound, UnauthorizedHttpResult>> (
            Guid id, ProgressoRequisicao requisicao, ClaimsPrincipal principal, ServicoRegistros servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            return Responder(await servico.AtualizarProgressoAsync(id, requisicao.Valor, requisicao.Modo, requisicao.TotalPaginas, requisicao.RegistradoEm, usuarioId, ct));
        })
        .ComIdempotencia()
        .WithName("AtualizarProgresso")
        .WithSummary("Nova posição no ciclo atual (valor absoluto, na unidade do modo). Põe em curso o que estava desejado, pausado ou abandonado e reabre série em dia com novidade.");

        registros.MapPut("/{id:guid}/nota", async Task<Results<Ok<RegistroResposta>, ValidationProblem, ProblemHttpResult, NotFound, UnauthorizedHttpResult>> (
            Guid id, NotaRequisicao requisicao, ClaimsPrincipal principal, ServicoRegistros servico, CancellationToken ct) =>
            UsuarioId(principal) is { } usuarioId
                ? Responder(await servico.AvaliarAsync(id, requisicao.Nota, usuarioId, ct))
                : TypedResults.Unauthorized())
        .WithName("AvaliarRegistro")
        .WithSummary("Dá a nota (0,5 a 5, em meias estrelas) ou a tira com null. Nota 5 é o selo pessoal Aclamado.");

        registros.MapPut("/{id:guid}/favorito", async Task<Results<Ok<RegistroResposta>, ValidationProblem, ProblemHttpResult, NotFound, UnauthorizedHttpResult>> (
            Guid id, FavoritoRequisicao requisicao, ClaimsPrincipal principal, ServicoRegistros servico, CancellationToken ct) =>
            UsuarioId(principal) is { } usuarioId
                ? Responder(await servico.FavoritarAsync(id, requisicao.Favorito, usuarioId, ct))
                : TypedResults.Unauthorized())
        .WithName("FavoritarRegistro")
        .WithSummary("Favorita (lucerna) ou desfavorita a obra.");

        registros.MapPut("/{id:guid}/onde-consumiu", async Task<Results<Ok<RegistroResposta>, ValidationProblem, ProblemHttpResult, NotFound, UnauthorizedHttpResult>> (
            Guid id, OndeConsumiuRequisicao requisicao, ClaimsPrincipal principal, ServicoRegistros servico, CancellationToken ct) =>
            UsuarioId(principal) is { } usuarioId
                ? Responder(await servico.DefinirOndeConsumiuAsync(id, requisicao.Tags ?? [], usuarioId, ct))
                : TypedResults.Unauthorized())
        .WithName("DefinirOndeConsumiu")
        .WithSummary("Troca as tags de onde o ciclo atual foi consumido (até 5). Nomes conhecidos ficam com a grafia que já existia.");

        registros.MapPut("/{id:guid}/termino", async Task<Results<Ok<RegistroResposta>, ValidationProblem, ProblemHttpResult, NotFound, UnauthorizedHttpResult>> (
            Guid id, TerminoRequisicao requisicao, ClaimsPrincipal principal, ServicoRegistros servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            var (data, erro) = Data(requisicao.Data);
            if (erro is not null)
            {
                return erro;
            }

            return data is { } d
                ? Responder(await servico.CorrigirTerminoAsync(id, d, usuarioId, ct))
                : Invalido(new FalhaRegistro.DadoInvalido("data", "Informe a data de término."));
        })
        .WithName("CorrigirTermino")
        .WithSummary("Confirma ou corrige a data de término do ciclo atual, já concluído.");

        v1.MapGet("/tags-consumo", async Task<Results<Ok<TagsConsumoResposta>, ValidationProblem, UnauthorizedHttpResult>> (
            string acervo, ClaimsPrincipal principal, ServicoRegistros servico, CancellationToken ct) =>
        {
            if (UsuarioId(principal) is not { } usuarioId)
            {
                return TypedResults.Unauthorized();
            }

            if (!CodigoEnum.TentarLer<TipoObra>(acervo, out var tipo))
            {
                return TypedResults.ValidationProblem(
                    new Dictionary<string, string[]> { ["acervo"] = ["Acervo desconhecido."] }, title: "Confira os dados.");
            }

            var (padrao, minhas) = await servico.TagsAsync(usuarioId, tipo, ct);
            return TypedResults.Ok(new TagsConsumoResposta(padrao, minhas));
        })
        .RequireAuthorization()
        .WithTags("Biblioteca")
        .WithName("ListarTagsConsumo")
        .WithSummary("Sugestões de onde consumiu: as tags padrão do acervo e as que a pessoa já usou nele.");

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
            ResultadoRegistro.Ok ok => TypedResults.Ok(RegistroResposta.De(ok.Registro, ok.Obra)),
            ResultadoRegistro.NaoEncontrado => TypedResults.NotFound(),
            ResultadoRegistro.Recusado { Falha: FalhaRegistro.DadoInvalido d } => Invalido(d),
            ResultadoRegistro.Recusado { Falha: FalhaRegistro.TransicaoInvalida t } => Transicao(t),
            ResultadoRegistro.Recusado { Falha: FalhaRegistro.Desatualizado d } => Desatualizado(d),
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

    private static ProblemHttpResult Desatualizado(FalhaRegistro.Desatualizado d) => TypedResults.Problem(
        title: "O registro mudou depois desta atualização, que não foi aplicada para não desfazer a mudança mais nova.",
        statusCode: StatusCodes.Status409Conflict,
        extensions: new Dictionary<string, object?> { ["codigo"] = "registro_desatualizado", ["atualizadoEm"] = d.AtualizadoEm });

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

/// <summary>Nota em meias estrelas; null tira a nota.</summary>
internal sealed record NotaRequisicao(decimal? Nota);

internal sealed record FavoritoRequisicao(bool Favorito);

internal sealed record OndeConsumiuRequisicao(IReadOnlyList<string?>? Tags);

internal sealed record TerminoRequisicao(DataRequisicao? Data);

internal sealed record TagsConsumoResposta(IReadOnlyList<string> Padrao, IReadOnlyList<string> Minhas);

internal sealed record DataResposta(DateOnly Valor, PrecisaoData Precisao)
{
    public static DataResposta? De(DataAproximada? data) => data is { } d ? new(d.Data, d.Precisao) : null;
}

internal sealed record CicloResposta(
    Guid Id, int Numero, StatusRegistro Status, DataResposta? Inicio, DataResposta? Fim, string? MotivoAbandono, IReadOnlyList<string> OndeConsumiu);

internal sealed record EventoStatusResposta(StatusRegistro? De, StatusRegistro Para, DateTimeOffset Em, int Ciclo);

/// <summary><c>registradoEm</c>: só na fila offline, quando a pessoa fez a atualização (recusada se o registro mudou depois).</summary>
internal sealed record ProgressoRequisicao(int Valor, ModoProgresso? Modo, int? TotalPaginas, DateTimeOffset? RegistradoEm = null);

/// <summary>Episódio como temporada e número ("T2 E07").</summary>
internal sealed record EpisodioResposta(int Temporada, int Episodio);

/// <summary>
/// Progresso do ciclo atual (docs/04 §2). <c>Total</c> é nulo quando não se sabe onde termina
/// (ex.: livro sem número de páginas). Em séries, <c>Ultimo</c> é o último episódio visto e
/// <c>Proximo</c>, o seguinte (nulo ao chegar ao fim do que foi lançado).
/// </summary>
internal sealed record ProgressoResposta(
    ModoProgresso Modo,
    IReadOnlyList<ModoProgresso> ModosDisponiveis,
    int Valor,
    int? Total,
    int? TotalPaginasEdicao,
    bool PodeAtualizar,
    bool ChegouAoFim,
    bool EmDia,
    DateOnly? EmDiaDesde,
    bool NovidadeDisponivel,
    EpisodioResposta? Ultimo,
    EpisodioResposta? Proximo)
{
    public static ProgressoResposta De(Registro r, ObraProgresso obra)
    {
        var ciclo = r.CicloAtual;
        var total = obra.Total(ciclo.ModoProgresso, ciclo.TotalPersonalizado);
        var serie = ciclo.ModoProgresso == ModoProgresso.Episodios;
        return new(
            ciclo.ModoProgresso,
            obra.ModosDisponiveis,
            ciclo.ProgressoAtual,
            total,
            ciclo.TotalPersonalizado,
            r.PodeAtualizarProgresso(obra),
            r.Status != StatusRegistro.Concluido && total > 0 && ciclo.ProgressoAtual >= total,
            r.EstaEmDia(obra),
            ciclo.EmDiaDesde,
            r.TemNovidade(obra),
            serie ? Episodio(obra.Posicao(ciclo.ProgressoAtual)) : null,
            serie ? Episodio(obra.Posicao(ciclo.ProgressoAtual + 1)) : null);
    }

    private static EpisodioResposta? Episodio((int Temporada, int Episodio)? posicao) =>
        posicao is { } p ? new(p.Temporada, p.Episodio) : null;
}

/// <summary>Um ponto do gráfico de ritmo: quando, onde parou e quanto andou (unidade normalizada).</summary>
internal sealed record PontoRitmoResposta(DateTimeOffset Em, ModoProgresso Modo, int Valor, int? Delta);

internal sealed record RegistroResposta(
    Guid Id,
    Guid ObraId,
    StatusRegistro Status,
    DateTimeOffset CriadoEm,
    DateTimeOffset AtualizadoEm,
    decimal? Nota,
    bool Favorito,
    bool Aclamado,
    IReadOnlyList<StatusRegistro> TransicoesPermitidas,
    bool PodeConsumirDeNovo,
    ProgressoResposta Progresso,
    IReadOnlyList<PontoRitmoResposta> Ritmo,
    IReadOnlyList<CicloResposta> Ciclos,
    IReadOnlyList<EventoStatusResposta> Eventos)
{
    /// <summary>
    /// Ciclos do mais recente para o mais antigo; os anteriores ao atual estão concluídos.
    /// O ritmo é do ciclo atual, em ordem cronológica.
    /// </summary>
    public static RegistroResposta De(Registro r, ObraProgresso obra)
    {
        var atual = r.CicloAtual;
        var numeros = r.Ciclos.ToDictionary(c => c.Id, c => c.Numero);
        return new(
            r.Id, r.ObraId, r.Status, r.CriadoEm, r.AtualizadoEm, r.Nota, r.Favorito, r.Aclamado,
            r.TransicoesPermitidas, r.PodeConsumirDeNovo,
            ProgressoResposta.De(r, obra),
            [.. r.Progresso.Where(h => h.CicloId == atual.Id).OrderBy(h => h.Em).ThenBy(h => h.Id)
                .Select(h => new PontoRitmoResposta(h.Em, h.Modo, h.Valor, h.Delta))],
            [.. r.Ciclos.OrderByDescending(c => c.Numero).Select(c => new CicloResposta(
                c.Id, c.Numero, c.Numero == atual.Numero ? r.Status : StatusRegistro.Concluido,
                DataResposta.De(c.Inicio), DataResposta.De(c.Fim), c.MotivoAbandono, c.OndeConsumiu))],
            [.. r.Eventos.OrderByDescending(e => e.Em).ThenByDescending(e => e.Id)
                .Select(e => new EventoStatusResposta(e.De, e.Para, e.Em, numeros[e.CicloId]))]);
    }
}
