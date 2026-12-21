using Clio.Domain.Acervos;
using Clio.Domain.Biblioteca;
using Clio.Domain.Estatisticas;
using Clio.Domain.Obras;
using Clio.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Clio.Infrastructure.Estatisticas;

/// <summary>Um ciclo concluído no Pergaminho do Tempo, com o que a entrada mostra da obra.</summary>
public sealed record EntradaPergaminho(Ciclo Ciclo, Registro Registro, Obra Obra)
{
    /// <summary>Releitura ou reassistida: não é o primeiro ciclo da obra.</summary>
    public bool Releitura => Ciclo.Numero > 1;

    /// <summary>Série reaberta por novidade: conta pela última vez que ficou em dia.</summary>
    public bool EmDia => Ciclo.FimData is null;

    public DataAproximada Data => Ciclo.Fim ?? DataAproximada.Dia(Ciclo.EmDiaDesde!.Value);
}

/// <param name="Anos">Anos com algum ciclo concluído (no filtro de acervo), do mais recente ao mais antigo.</param>
public sealed record Pergaminho(int Ano, IReadOnlyList<EntradaPergaminho> Entradas, IReadOnlyList<int> Anos);

public sealed record TotalAcervo(TipoObra Acervo, int Concluidos, int? Meta);

/// <param name="AnoAtual">"Este ano" no fuso da pessoa: as metas só se editam nele e no seguinte.</param>
public sealed record Clepsidra(int Ano, int AnoAtual, IReadOnlyList<TotalAcervo> Acervos);

/// <summary>
/// O tempo da pessoa (docs/03 §2.2 e docs/06 §1): os ciclos concluídos por ano, os totais por
/// acervo e as metas anuais. Tudo conta ciclos concluídos, então releituras entram de novo.
/// </summary>
public sealed class ServicoTempo(ClioDbContext db, Calendario calendario, TimeProvider relogio)
{
    /// <summary>Ciclos concluídos da pessoa, com a data em que contam (término ou "em dia").</summary>
    private IQueryable<LinhaCiclo> Concluidos(Guid usuarioId, TipoObra? acervo)
    {
        var linhas =
            from c in db.Set<Ciclo>()
            join r in db.Set<Registro>() on c.RegistroId equals r.Id
            join o in db.Obras on r.ObraId equals o.Id
            where r.UsuarioId == usuarioId && (c.FimData != null || c.EmDiaDesde != null)
            select new LinhaCiclo { C = c, R = r, O = o, Em = (c.FimData ?? c.EmDiaDesde)!.Value };
        return acervo is { } tipo ? linhas.Where(l => l.O.Tipo == tipo) : linhas;
    }

    public async Task<int> AnoAtualAsync(Guid usuarioId, CancellationToken ct) =>
        (await calendario.HojeAsync(usuarioId, ct)).Year;

    /// <summary>Um ano do Pergaminho (sem ano: o mais recente com conclusões, ou o atual).</summary>
    public async Task<Pergaminho> PergaminhoAsync(Guid usuarioId, int? ano, TipoObra? acervo, CancellationToken ct)
    {
        var anos = await Concluidos(usuarioId, acervo)
            .Select(l => l.Em.Year)
            .Distinct()
            .OrderByDescending(a => a)
            .ToListAsync(ct);
        var escolhido = ano ?? (anos.Count > 0 ? anos[0] : await AnoAtualAsync(usuarioId, ct));

        var (de, ate) = Limites(escolhido);
        var linhas = await Concluidos(usuarioId, acervo)
            .Where(l => l.Em >= de && l.Em < ate)
            .AsNoTracking()
            .ToListAsync(ct);

        // Mais recente primeiro. Datas aproximadas ficam no 1º dia do período, então "algum dia
        // de março" vem depois dos dias de março e "em algum momento do ano" fecha o ano.
        var entradas = linhas
            .Select(l => new EntradaPergaminho(l.C, l.R, l.O))
            .OrderByDescending(e => e.Data.Data)
            .ThenBy(e => e.Data.Precisao)
            .ThenByDescending(e => e.Registro.AtualizadoEm)
            .ThenByDescending(e => e.Ciclo.Numero)
            .ToList();
        return new Pergaminho(escolhido, entradas, anos);
    }

    /// <summary>Total do ano por acervo, com a meta de cada um (sem ano: o atual).</summary>
    public async Task<Clepsidra> ClepsidraAsync(Guid usuarioId, int? ano, CancellationToken ct)
    {
        var anoAtual = await AnoAtualAsync(usuarioId, ct);
        var escolhido = ano ?? anoAtual;
        var (de, ate) = Limites(escolhido);

        var totais = await Concluidos(usuarioId, null)
            .Where(l => l.Em >= de && l.Em < ate)
            .GroupBy(l => l.O.Tipo)
            .Select(g => new { Tipo = g.Key, Total = g.Count() })
            .ToDictionaryAsync(g => g.Tipo, g => g.Total, ct);
        var metas = await db.Metas
            .Where(m => m.UsuarioId == usuarioId && m.Ano == escolhido)
            .ToDictionaryAsync(m => m.Acervo, m => m.Alvo, ct);

        return new Clepsidra(escolhido, anoAtual,
            [.. Acervo.Todos.Select(a => new TotalAcervo(a.Tipo, totais.GetValueOrDefault(a.Tipo), metas.TryGetValue(a.Tipo, out var alvo) ? alvo : null))]);
    }

    /// <summary>Cria ou troca a meta. Devolve o erro de validação, ou nulo.</summary>
    public async Task<(string Campo, string Mensagem)?> DefinirMetaAsync(Guid usuarioId, int ano, TipoObra acervo, int alvo, CancellationToken ct)
    {
        if (Meta.ValidarAno(ano, await AnoAtualAsync(usuarioId, ct)) is { } erroAno)
        {
            return ("ano", erroAno);
        }

        if (Meta.ValidarAlvo(alvo) is { } erroAlvo)
        {
            return ("alvo", erroAlvo);
        }

        var meta = await db.Metas.SingleOrDefaultAsync(m => m.UsuarioId == usuarioId && m.Ano == ano && m.Acervo == acervo, ct);
        if (meta is null)
        {
            db.Metas.Add(Meta.Nova(usuarioId, ano, acervo, alvo, relogio.GetUtcNow()));
        }
        else
        {
            meta.Definir(alvo, relogio.GetUtcNow());
        }

        await db.SaveChangesAsync(ct);
        return null;
    }

    /// <summary>Tira a meta (o acervo some da Clepsidra). Devolve o erro de validação, ou nulo.</summary>
    public async Task<string?> RemoverMetaAsync(Guid usuarioId, int ano, TipoObra acervo, CancellationToken ct)
    {
        if (Meta.ValidarAno(ano, await AnoAtualAsync(usuarioId, ct)) is { } erro)
        {
            return erro;
        }

        await db.Metas.Where(m => m.UsuarioId == usuarioId && m.Ano == ano && m.Acervo == acervo).ExecuteDeleteAsync(ct);
        return null;
    }

    private static (DateOnly De, DateOnly Ate) Limites(int ano) => (new DateOnly(ano, 1, 1), new DateOnly(ano + 1, 1, 1));

    // Inicialização por membros: o EF traduz os filtros que vêm depois do Select.
    private sealed class LinhaCiclo
    {
        public Ciclo C { get; init; } = null!;
        public Registro R { get; init; } = null!;
        public Obra O { get; init; } = null!;
        public DateOnly Em { get; init; }
    }
}
