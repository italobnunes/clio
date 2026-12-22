using Clio.Domain;
using Clio.Domain.Acervos;
using Clio.Domain.Biblioteca;
using Clio.Domain.Contas;
using Clio.Domain.Obras;
using Clio.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Clio.Infrastructure.Biblioteca;

public abstract record ResultadoRegistro
{
    /// <summary>O registro e o que ele precisa da obra para mostrar o progresso.</summary>
    public sealed record Ok(Registro Registro, ObraProgresso Obra) : ResultadoRegistro;

    /// <summary>Registro (ou obra) inexistente ou de outra pessoa: para quem pede, não existe.</summary>
    public sealed record NaoEncontrado : ResultadoRegistro;

    public sealed record JaExiste(Guid RegistroId) : ResultadoRegistro;

    public sealed record Recusado(FalhaRegistro Falha) : ResultadoRegistro;
}

/// <summary>Registros, ciclos, status e progresso da biblioteca de cada pessoa (docs/04 §1 e §2).</summary>
public sealed class ServicoRegistros(ClioDbContext db, TimeProvider relogio)
{
    public async Task<ResultadoRegistro.Ok?> ObterPorObraAsync(Guid obraId, Guid usuarioId, CancellationToken ct)
    {
        var registro = await Registros().AsNoTracking().SingleOrDefaultAsync(r => r.ObraId == obraId && r.UsuarioId == usuarioId, ct);
        return registro is null ? null : new ResultadoRegistro.Ok(registro, await ObraAsync(registro.ObraId, ct));
    }

    public async Task<ResultadoRegistro> CriarAsync(
        Guid obraId, StatusRegistro status, DataAproximada? data, Guid usuarioId, CancellationToken ct)
    {
        var obraEntidade = await db.Obras.AsNoTracking().SingleOrDefaultAsync(
            o => o.Id == obraId && (o.StatusValidacao == StatusValidacao.Validada || o.CriadaPor == usuarioId), ct);
        if (obraEntidade is null)
        {
            return new ResultadoRegistro.NaoEncontrado();
        }

        if (await IdExistenteAsync(obraId, usuarioId, ct) is { } existente)
        {
            return new ResultadoRegistro.JaExiste(existente);
        }

        var obra = ObraProgresso.De(obraEntidade);
        var falha = Registro.Criar(usuarioId, obraId, obra, status, data, await HojeAsync(usuarioId, ct), relogio.GetUtcNow(), out var registro);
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

        return new ResultadoRegistro.Ok(registro!, obra);
    }

    public Task<ResultadoRegistro> MudarStatusAsync(
        Guid registroId, StatusRegistro para, DataAproximada? data, string? motivo, Guid usuarioId, CancellationToken ct) =>
        AlterarAsync(registroId, usuarioId, (r, obra, hoje, agora) => r.MudarStatus(obra, para, data, motivo, hoje, agora), ct);

    public Task<ResultadoRegistro> ConsumirDeNovoAsync(Guid registroId, DataAproximada? data, Guid usuarioId, CancellationToken ct) =>
        AlterarAsync(registroId, usuarioId, (r, _, hoje, agora) => r.ConsumirDeNovo(data, hoje, agora), ct);

    /// <summary>
    /// <paramref name="registradoEm"/>: quando a pessoa fez a atualização, se ela vem da fila offline.
    /// Se o registro mudou depois disso, ela é recusada em vez de desfazer a mudança mais nova.
    /// </summary>
    public Task<ResultadoRegistro> AtualizarProgressoAsync(
        Guid registroId, int valor, ModoProgresso? modo, int? totalPaginas, DateTimeOffset? registradoEm, Guid usuarioId, CancellationToken ct) =>
        AlterarAsync(registroId, usuarioId, (r, obra, hoje, agora) =>
            registradoEm is { } quando && r.AtualizadoEm > quando
                ? new FalhaRegistro.Desatualizado(r.AtualizadoEm)
                : r.AtualizarProgresso(obra, valor, modo, totalPaginas, hoje, agora), ct);

    public Task<ResultadoRegistro> AvaliarAsync(Guid registroId, decimal? nota, Guid usuarioId, CancellationToken ct) =>
        AlterarAsync(registroId, usuarioId, (r, _, _, agora) => r.Avaliar(nota, agora), ct);

    public Task<ResultadoRegistro> FavoritarAsync(Guid registroId, bool favorito, Guid usuarioId, CancellationToken ct) =>
        AlterarAsync(registroId, usuarioId, (r, _, _, agora) =>
        {
            r.Favoritar(favorito, agora);
            return null;
        }, ct);

    public Task<ResultadoRegistro> CorrigirTerminoAsync(Guid registroId, DataAproximada data, Guid usuarioId, CancellationToken ct) =>
        AlterarAsync(registroId, usuarioId, (r, _, hoje, agora) => r.CorrigirTermino(data, hoje, agora), ct);

    /// <summary>Onde o ciclo atual foi consumido; nomes que já existem (padrão ou da pessoa) ficam com a grafia de antes.</summary>
    public async Task<ResultadoRegistro> DefinirOndeConsumiuAsync(
        Guid registroId, IReadOnlyList<string?> tags, Guid usuarioId, CancellationToken ct)
    {
        var minhas = await TagsUsadasAsync(usuarioId, null, ct);
        return await AlterarAsync(registroId, usuarioId, (r, obra, _, agora) =>
            r.DefinirOndeConsumiu(OndeConsumiu.Resolver(tags, [.. OndeConsumiu.Padrao(obra.Tipo), .. minhas]), agora), ct);
    }

    /// <summary>Sugestões de "onde consumiu": as padrão do acervo e as que a pessoa já usou nele, das mais usadas.</summary>
    public async Task<(IReadOnlyList<string> Padrao, IReadOnlyList<string> Minhas)> TagsAsync(
        Guid usuarioId, TipoObra tipo, CancellationToken ct)
    {
        var padrao = OndeConsumiu.Padrao(tipo);
        var chaves = padrao.Select(Texto.Normalizar).ToHashSet(StringComparer.Ordinal);
        var minhas = (await TagsUsadasAsync(usuarioId, tipo, ct)).Where(t => !chaves.Contains(Texto.Normalizar(t))).ToList();
        return (padrao, minhas);
    }

    /// <summary>Tags dos ciclos da pessoa (num acervo ou em todos), da mais usada para a menos.</summary>
    private async Task<List<string>> TagsUsadasAsync(Guid usuarioId, TipoObra? tipo, CancellationToken ct)
    {
        var registros = db.Set<Registro>().Where(r => r.UsuarioId == usuarioId);
        if (tipo is { } t)
        {
            registros = registros.Where(r => db.Obras.Any(o => o.Id == r.ObraId && o.Tipo == t));
        }

        var listas = await registros.SelectMany(r => r.Ciclos).Where(c => c.OndeConsumiu.Count > 0).Select(c => c.OndeConsumiu).ToListAsync(ct);
        return [.. listas.SelectMany(l => l)
            .GroupBy(Texto.Normalizar, StringComparer.Ordinal)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => g.First())];
    }

    /// <summary>Tira a obra da biblioteca, com ciclos e histórico. Devolve falso se não havia registro.</summary>
    public async Task<bool> RemoverAsync(Guid registroId, Guid usuarioId, CancellationToken ct) =>
        await db.Set<Registro>().Where(r => r.Id == registroId && r.UsuarioId == usuarioId).ExecuteDeleteAsync(ct) > 0;

    private async Task<ResultadoRegistro> AlterarAsync(
        Guid registroId, Guid usuarioId, Func<Registro, ObraProgresso, DateOnly, DateTimeOffset, FalhaRegistro?> alteracao, CancellationToken ct)
    {
        var registro = await Registros().SingleOrDefaultAsync(r => r.Id == registroId && r.UsuarioId == usuarioId, ct);
        if (registro is null)
        {
            return new ResultadoRegistro.NaoEncontrado();
        }

        var obra = await ObraAsync(registro.ObraId, ct);
        if (alteracao(registro, obra, await HojeAsync(usuarioId, ct), relogio.GetUtcNow()) is { } falha)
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

        return new ResultadoRegistro.Ok(registro, obra);
    }

    private IQueryable<Registro> Registros() =>
        db.Set<Registro>().Include(r => r.Ciclos).Include(r => r.Eventos).Include(r => r.Progresso).AsSplitQuery();

    /// <summary>A obra de um registro existe sempre (a FK impede apagar obra com registros).</summary>
    private async Task<ObraProgresso> ObraAsync(Guid obraId, CancellationToken ct) =>
        ObraProgresso.De(await db.Obras.AsNoTracking().SingleAsync(o => o.Id == obraId, ct));

    private Task<Guid?> IdExistenteAsync(Guid obraId, Guid usuarioId, CancellationToken ct) =>
        db.Set<Registro>()
            .Where(r => r.ObraId == obraId && r.UsuarioId == usuarioId)
            .Select(r => (Guid?)r.Id)
            .SingleOrDefaultAsync(ct);

    /// <summary>"Hoje" no fuso da pessoa: datas de início e término são do calendário dela.</summary>
    private Task<DateOnly> HojeAsync(Guid usuarioId, CancellationToken ct) => new Calendario(db, relogio).HojeAsync(usuarioId, ct);
}
