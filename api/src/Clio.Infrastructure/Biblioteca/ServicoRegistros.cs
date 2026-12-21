using Clio.Domain.Biblioteca;
using Clio.Domain.Contas;
using Clio.Domain.Obras;
using Clio.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Clio.Infrastructure.Biblioteca;

public abstract record ResultadoRegistro
{
    public sealed record Ok(Registro Registro) : ResultadoRegistro;

    /// <summary>Registro (ou obra) inexistente ou de outra pessoa: para quem pede, não existe.</summary>
    public sealed record NaoEncontrado : ResultadoRegistro;

    public sealed record JaExiste(Guid RegistroId) : ResultadoRegistro;

    public sealed record Recusado(FalhaRegistro Falha) : ResultadoRegistro;
}

/// <summary>Registros, ciclos e status da biblioteca de cada pessoa (docs/04 §1).</summary>
public sealed class ServicoRegistros(ClioDbContext db, TimeProvider relogio)
{
    public Task<Registro?> ObterPorObraAsync(Guid obraId, Guid usuarioId, CancellationToken ct) =>
        Registros().AsNoTracking().SingleOrDefaultAsync(r => r.ObraId == obraId && r.UsuarioId == usuarioId, ct);

    public async Task<ResultadoRegistro> CriarAsync(
        Guid obraId, StatusRegistro status, DataAproximada? data, Guid usuarioId, CancellationToken ct)
    {
        var obraVisivel = await db.Obras.AnyAsync(
            o => o.Id == obraId && (o.StatusValidacao == StatusValidacao.Validada || o.CriadaPor == usuarioId), ct);
        if (!obraVisivel)
        {
            return new ResultadoRegistro.NaoEncontrado();
        }

        if (await IdExistenteAsync(obraId, usuarioId, ct) is { } existente)
        {
            return new ResultadoRegistro.JaExiste(existente);
        }

        var falha = Registro.Criar(usuarioId, obraId, status, data, await HojeAsync(usuarioId, ct), relogio.GetUtcNow(), out var registro);
        if (falha is not null)
        {
            return new ResultadoRegistro.Recusado(falha);
        }

        db.Add(registro!);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Duas requisições ao mesmo tempo: a outra venceu.
            db.ChangeTracker.Clear();
            return await IdExistenteAsync(obraId, usuarioId, ct) is { } id
                ? new ResultadoRegistro.JaExiste(id)
                : throw new InvalidOperationException("Conflito ao criar registro sem registro existente.", ex);
        }

        return new ResultadoRegistro.Ok(registro!);
    }

    public Task<ResultadoRegistro> MudarStatusAsync(
        Guid registroId, StatusRegistro para, DataAproximada? data, string? motivo, Guid usuarioId, CancellationToken ct) =>
        AlterarAsync(registroId, usuarioId, (r, hoje, agora) => r.MudarStatus(para, data, motivo, hoje, agora), ct);

    public Task<ResultadoRegistro> ConsumirDeNovoAsync(Guid registroId, DataAproximada? data, Guid usuarioId, CancellationToken ct) =>
        AlterarAsync(registroId, usuarioId, (r, hoje, agora) => r.ConsumirDeNovo(data, hoje, agora), ct);

    /// <summary>Tira a obra da biblioteca, com ciclos e histórico. Devolve falso se não havia registro.</summary>
    public async Task<bool> RemoverAsync(Guid registroId, Guid usuarioId, CancellationToken ct) =>
        await db.Set<Registro>().Where(r => r.Id == registroId && r.UsuarioId == usuarioId).ExecuteDeleteAsync(ct) > 0;

    private async Task<ResultadoRegistro> AlterarAsync(
        Guid registroId, Guid usuarioId, Func<Registro, DateOnly, DateTimeOffset, FalhaRegistro?> alteracao, CancellationToken ct)
    {
        var registro = await Registros().SingleOrDefaultAsync(r => r.Id == registroId && r.UsuarioId == usuarioId, ct);
        if (registro is null)
        {
            return new ResultadoRegistro.NaoEncontrado();
        }

        if (alteracao(registro, await HojeAsync(usuarioId, ct), relogio.GetUtcNow()) is { } falha)
        {
            return new ResultadoRegistro.Recusado(falha);
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // "Ler de novo" duas vezes ao mesmo tempo: o mesmo número de ciclo já foi gravado.
            return new ResultadoRegistro.Recusado(new FalhaRegistro.TransicaoInvalida(StatusRegistro.EmCurso, StatusRegistro.EmCurso));
        }

        return new ResultadoRegistro.Ok(registro);
    }

    private IQueryable<Registro> Registros() =>
        db.Set<Registro>().Include(r => r.Ciclos).Include(r => r.Eventos).AsSplitQuery();

    private Task<Guid?> IdExistenteAsync(Guid obraId, Guid usuarioId, CancellationToken ct) =>
        db.Set<Registro>()
            .Where(r => r.ObraId == obraId && r.UsuarioId == usuarioId)
            .Select(r => (Guid?)r.Id)
            .SingleOrDefaultAsync(ct);

    /// <summary>"Hoje" no fuso da pessoa: datas de início e término são do calendário dela.</summary>
    private async Task<DateOnly> HojeAsync(Guid usuarioId, CancellationToken ct)
    {
        var fuso = await db.Perfis.Where(p => p.UsuarioId == usuarioId).Select(p => p.FusoHorario).SingleOrDefaultAsync(ct)
            ?? Perfil.FusoPadrao;
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(fuso, out var zona))
        {
            zona = TimeZoneInfo.FindSystemTimeZoneById(Perfil.FusoPadrao);
        }

        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(relogio.GetUtcNow(), zona).DateTime);
    }
}
