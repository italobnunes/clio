using Clio.Domain.Acervos;
using Clio.Domain.Biblioteca;
using Clio.Domain.Obras;
using Clio.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Clio.Infrastructure.Biblioteca;

public enum OrdemBiblioteca
{
    /// <summary>O que mexeu por último primeiro (concluídos: o que terminou por último).</summary>
    Recentes = 1,
    Titulo = 2,

    /// <summary>Da maior nota para a menor; sem nota por último.</summary>
    Nota = 3,
}

/// <summary>Filtros da Biblioteca de Alexandria (docs/03 §2.1). Nulo é "todos".</summary>
public sealed record FiltroBiblioteca(
    TipoObra? Acervo,
    StatusRegistro Status,
    string? Genero,
    int? Ano,
    OrdemBiblioteca Ordem,
    int Pagina,
    int Tamanho,
    decimal? NotaMinima = null,
    string? Consumo = null,
    bool Favoritos = false)
{
    public const int TamanhoMaximo = 100;
}

/// <summary>Um item da biblioteca: o registro, o ciclo atual e o que a lista precisa da obra.</summary>
public sealed record ItemBiblioteca(Registro Registro, Obra Obra, ObraProgresso Progresso);

public sealed record PaginaBiblioteca(
    IReadOnlyList<ItemBiblioteca> Itens,
    bool TemMais,
    IReadOnlyDictionary<StatusRegistro, int> Contagem,
    IReadOnlyList<Genero> Generos,
    IReadOnlyList<int> Anos,
    IReadOnlyList<string> Consumos);

/// <summary>
/// Leitura da biblioteca de uma pessoa: lista por acervo e status, com contagem por aba e as
/// opções de filtro que existem no acervo dela (gêneros e anos).
/// </summary>
public sealed class ServicoBiblioteca(ClioDbContext db)
{
    // Inicialização por membros (não construtor): o EF traduz os filtros que vêm depois do Select.
    private sealed class Linha
    {
        public Registro R { get; init; } = null!;
        public Obra O { get; init; } = null!;
        public Ciclo C { get; init; } = null!;
    }

    public async Task<PaginaBiblioteca> ListarAsync(Guid usuarioId, FiltroBiblioteca filtro, CancellationToken ct)
    {
        var doAcervo = Linhas(usuarioId);
        if (filtro.Acervo is { } acervo)
        {
            doAcervo = doAcervo.Where(l => l.O.Tipo == acervo);
        }

        // As opções de filtro vêm do acervo inteiro, para um filtro não esconder os outros.
        var generos = await doAcervo
            .SelectMany(l => l.O.Generos)
            .Distinct()
            .OrderBy(g => g.Nome)
            .ToListAsync(ct);
        var anos = await doAcervo
            .Select(l => l.C.FimData != null ? l.C.FimData.Value.Year
                : l.C.InicioData != null ? l.C.InicioData.Value.Year
                : l.R.CriadoEm.Year)
            .Distinct()
            .OrderByDescending(a => a)
            .ToListAsync(ct);
        // Onde consumiu: as tags de qualquer ciclo, para achar também a primeira leitura.
        var consumos = await doAcervo
            .SelectMany(l => l.R.Ciclos)
            .SelectMany(c => c.OndeConsumiu)
            .Distinct()
            .OrderBy(t => t)
            .ToListAsync(ct);

        var filtradas = doAcervo;
        if (!string.IsNullOrWhiteSpace(filtro.Genero))
        {
            filtradas = filtradas.Where(l => l.O.Generos.Any(g => g.Slug == filtro.Genero));
        }

        if (filtro.Ano is { } ano)
        {
            // Período: o ano em que terminou; sem término, o de início; sem datas, o de entrada.
            filtradas = filtradas.Where(l => l.C.FimData != null ? l.C.FimData.Value.Year == ano
                : l.C.InicioData != null ? l.C.InicioData.Value.Year == ano
                : l.R.CriadoEm.Year == ano);
        }

        if (filtro.NotaMinima is { } minima)
        {
            filtradas = filtradas.Where(l => l.R.Nota >= minima);
        }

        if (!string.IsNullOrWhiteSpace(filtro.Consumo))
        {
            filtradas = filtradas.Where(l => l.R.Ciclos.Any(c => c.OndeConsumiu.Contains(filtro.Consumo)));
        }

        if (filtro.Favoritos)
        {
            filtradas = filtradas.Where(l => l.R.Favorito);
        }

        var contagem = await filtradas
            .GroupBy(l => l.R.Status)
            .Select(g => new { Status = g.Key, Total = g.Count() })
            .ToDictionaryAsync(g => g.Status, g => g.Total, ct);

        var daAba = filtradas.Where(l => l.R.Status == filtro.Status);
        var ordenadas = filtro.Ordem switch
        {
            OrdemBiblioteca.Titulo => daAba.OrderBy(l => l.O.TituloNormalizado).ThenBy(l => l.R.Id),
            OrdemBiblioteca.Nota => daAba.OrderByDescending(l => l.R.Nota.HasValue).ThenByDescending(l => l.R.Nota)
                .ThenBy(l => l.O.TituloNormalizado).ThenBy(l => l.R.Id),
            _ => filtro.Status switch
            {
                StatusRegistro.Concluido => daAba.OrderByDescending(l => l.C.FimData.HasValue)
                    .ThenByDescending(l => l.C.FimData).ThenByDescending(l => l.R.AtualizadoEm).ThenBy(l => l.R.Id),
                StatusRegistro.Desejado => daAba.OrderByDescending(l => l.R.CriadoEm).ThenBy(l => l.R.Id),
                _ => daAba.OrderByDescending(l => l.R.AtualizadoEm).ThenBy(l => l.R.Id),
            },
        };

        var pagina = Math.Max(1, filtro.Pagina);
        var tamanho = Math.Clamp(filtro.Tamanho, 1, FiltroBiblioteca.TamanhoMaximo);
        var ids = await ordenadas
            .Select(l => l.R.Id)
            .Skip((pagina - 1) * tamanho)
            .Take(tamanho + 1)
            .ToListAsync(ct);
        var temMais = ids.Count > tamanho;
        if (temMais)
        {
            ids.RemoveAt(ids.Count - 1);
        }

        return new PaginaBiblioteca(await CarregarAsync(ids, ct), temMais, contagem, generos, anos, consumos);
    }

    /// <summary>Registros com o ciclo atual (sem histórico) e as obras com o necessário para o cartão.</summary>
    private async Task<IReadOnlyList<ItemBiblioteca>> CarregarAsync(List<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var registros = await db.Set<Registro>().AsNoTracking()
            .Include(r => r.Ciclos)
            .Where(r => ids.Contains(r.Id))
            .ToDictionaryAsync(r => r.Id, ct);
        var obraIds = registros.Values.Select(r => r.ObraId).Distinct().ToList();
        var obras = await db.Obras.AsNoTracking()
            .Include(o => o.Creditos).ThenInclude(c => c.Pessoa)
            .Include(o => o.Generos)
            .Include(o => o.Temporadas)
            .Where(o => obraIds.Contains(o.Id))
            .AsSplitQuery()
            .ToDictionaryAsync(o => o.Id, ct);

        return [.. ids.Select(id =>
        {
            var registro = registros[id];
            var obra = obras[registro.ObraId];
            return new ItemBiblioteca(registro, obra, ObraProgresso.De(obra));
        })];
    }

    private IQueryable<Linha> Linhas(Guid usuarioId) =>
        from r in db.Set<Registro>()
        where r.UsuarioId == usuarioId
        join o in db.Obras on r.ObraId equals o.Id
        let c = r.Ciclos.OrderByDescending(x => x.Numero).First()
        select new Linha { R = r, O = o, C = c };
}
