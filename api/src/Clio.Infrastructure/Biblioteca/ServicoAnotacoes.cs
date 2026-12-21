using Clio.Domain.Biblioteca;
using Clio.Domain.Contas;
using Clio.Domain.Obras;
using Clio.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Clio.Infrastructure.Biblioteca;

/// <summary>Uma anotação e como ela aparece para a dona agora (selada ou não).</summary>
public sealed record AnotacaoVista(Anotacao Anotacao, int NumeroCiclo, SeloAnotacao? Selo, (int Temporada, int Episodio)? Episodio);

/// <summary>As anotações de um registro, com o que é preciso para mostrá-las.</summary>
public sealed record AnotacoesDoRegistro(Guid RegistroId, ModoSpoiler ModoSpoiler, IReadOnlyList<AnotacaoVista> Anotacoes);

public abstract record ResultadoAnotacao
{
    public sealed record Ok(AnotacaoVista Anotacao) : ResultadoAnotacao;
    public sealed record NaoEncontrada : ResultadoAnotacao;
    public sealed record Recusada(FalhaRegistro.DadoInvalido Falha) : ResultadoAnotacao;
}

/// <summary>Anotações "durante" e "final" (docs/04 §3), sempre do dono do registro.</summary>
public sealed class ServicoAnotacoes(ClioDbContext db, TimeProvider relogio)
{
    /// <summary>Nulo se a obra não está na biblioteca da pessoa.</summary>
    public async Task<AnotacoesDoRegistro?> ListarPorObraAsync(Guid obraId, Guid usuarioId, CancellationToken ct)
    {
        var registro = await db.Set<Registro>().AsNoTracking().Include(r => r.Ciclos)
            .SingleOrDefaultAsync(r => r.ObraId == obraId && r.UsuarioId == usuarioId, ct);
        if (registro is null)
        {
            return null;
        }

        var obra = await ObraAsync(registro.ObraId, ct);
        var modo = await ModoSpoilerAsync(usuarioId, ct);
        var anotacoes = await db.Anotacoes.AsNoTracking().Where(a => a.RegistroId == registro.Id).ToListAsync(ct);
        var numeros = registro.Ciclos.ToDictionary(c => c.Id, c => c.Numero);

        // Ciclo mais recente primeiro; dentro dele, a final no topo e as "durante" pela âncora.
        var ordenadas = anotacoes
            .OrderByDescending(a => numeros[a.CicloId])
            .ThenByDescending(a => a.Tipo == TipoAnotacao.Final)
            .ThenBy(a => a.AncoraValor)
            .ThenBy(a => a.CriadaEm)
            .Select(a => Vista(a, numeros[a.CicloId], registro, obra, modo))
            .ToList();
        return new AnotacoesDoRegistro(registro.Id, modo, ordenadas);
    }

    public async Task<ResultadoAnotacao> CriarAsync(
        Guid registroId, TipoAnotacao tipo, string? texto, bool spoiler, Ancora? ancora, Guid usuarioId, CancellationToken ct)
    {
        var registro = await db.Set<Registro>().AsNoTracking().Include(r => r.Ciclos)
            .SingleOrDefaultAsync(r => r.Id == registroId && r.UsuarioId == usuarioId, ct);
        if (registro is null)
        {
            return new ResultadoAnotacao.NaoEncontrada();
        }

        var obra = await ObraAsync(registro.ObraId, ct);
        var doCiclo = await db.Anotacoes.AsNoTracking().Where(a => a.CicloId == registro.CicloAtual.Id).ToListAsync(ct);
        var falha = Anotacao.Criar(registro, obra, doCiclo, tipo, texto, spoiler, ancora, relogio.GetUtcNow(), out var anotacao);
        if (falha is not null)
        {
            return Recusar(falha);
        }

        db.Anotacoes.Add(anotacao!);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Duas anotações finais ao mesmo tempo no mesmo ciclo: a outra venceu.
            return new ResultadoAnotacao.Recusada(new("tipo", "Este ciclo já tem uma anotação final. Edite a que existe."));
        }

        return new ResultadoAnotacao.Ok(Vista(anotacao!, registro.CicloAtual.Numero, registro, obra, await ModoSpoilerAsync(usuarioId, ct)));
    }

    public async Task<ResultadoAnotacao> EditarAsync(
        Guid anotacaoId, string? texto, bool? spoiler, Ancora? ancora, Guid usuarioId, CancellationToken ct)
    {
        var anotacao = await db.Anotacoes.SingleOrDefaultAsync(a => a.Id == anotacaoId, ct);
        var registro = anotacao is null ? null : await db.Set<Registro>().AsNoTracking().Include(r => r.Ciclos)
            .SingleOrDefaultAsync(r => r.Id == anotacao.RegistroId && r.UsuarioId == usuarioId, ct);
        if (anotacao is null || registro is null)
        {
            return new ResultadoAnotacao.NaoEncontrada();
        }

        var obra = await ObraAsync(registro.ObraId, ct);
        var ciclo = registro.Ciclos.Single(c => c.Id == anotacao.CicloId);
        if (anotacao.Editar(texto, spoiler, ancora, obra, ciclo, relogio.GetUtcNow()) is { } falha)
        {
            return Recusar(falha);
        }

        await db.SaveChangesAsync(ct);
        return new ResultadoAnotacao.Ok(Vista(anotacao, ciclo.Numero, registro, obra, await ModoSpoilerAsync(usuarioId, ct)));
    }

    /// <summary>Falso se a anotação não existe ou não é da pessoa.</summary>
    public async Task<bool> RemoverAsync(Guid anotacaoId, Guid usuarioId, CancellationToken ct) =>
        await db.Anotacoes
            .Where(a => a.Id == anotacaoId && db.Set<Registro>().Any(r => r.Id == a.RegistroId && r.UsuarioId == usuarioId))
            .ExecuteDeleteAsync(ct) > 0;

    private static AnotacaoVista Vista(Anotacao a, int numeroCiclo, Registro registro, ObraProgresso obra, ModoSpoiler modo) =>
        new(a, numeroCiclo, a.SeloPara(registro, obra, modo),
            a.Ancora is { Modo: Domain.Acervos.ModoProgresso.Episodios } ancora ? obra.Posicao(ancora.Valor) : null);

    private static ResultadoAnotacao.Recusada Recusar(FalhaRegistro falha) => falha switch
    {
        FalhaRegistro.DadoInvalido d => new ResultadoAnotacao.Recusada(d),
        _ => throw new InvalidOperationException("Anotações só recusam por dado inválido."),
    };

    private async Task<ObraProgresso> ObraAsync(Guid obraId, CancellationToken ct) =>
        ObraProgresso.De(await db.Obras.AsNoTracking().Include(o => o.Temporadas).SingleAsync(o => o.Id == obraId, ct));

    private async Task<ModoSpoiler> ModoSpoilerAsync(Guid usuarioId, CancellationToken ct) =>
        await db.Preferencias.Where(p => p.UsuarioId == usuarioId).Select(p => (ModoSpoiler?)p.ModoSpoiler).SingleOrDefaultAsync(ct)
            ?? ModoSpoiler.AutoConcluidas;
}
