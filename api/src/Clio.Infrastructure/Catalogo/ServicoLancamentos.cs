using Clio.Domain.Acervos;
using Clio.Domain.Biblioteca;
using Clio.Domain.Obras;
using Clio.Infrastructure.Busca;
using Clio.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Clio.Infrastructure.Catalogo;

/// <summary>Um lançamento, com a obra do Clio e o status na biblioteca quando já existem.</summary>
public sealed record Lancamento(ObraExterna Obra, Guid? ObraId, StatusRegistro? Status);

public sealed record ResultadoLancamentos(SituacaoExterna Situacao, IReadOnlyList<Lancamento> Itens);

/// <summary>
/// Trilho "Lançamentos" do Museion (docs/03 §2.3, entrega 1.13): estreias recentes das fontes
/// externas que têm esse feed (hoje, só o TMDB: filmes e séries). Quem já foi trazido ao catálogo
/// local abre direto a página da obra, e o que já está na biblioteca mostra o status.
/// </summary>
public sealed partial class ServicoLancamentos(
    ClioDbContext db,
    IEnumerable<ICatalogoExterno> catalogos,
    ILogger<ServicoLancamentos> log)
{
    private static readonly TimeSpan TempoMaximo = TimeSpan.FromSeconds(6);

    /// <summary>Acervos com feed de lançamentos (os livros ficam de fora: a Open Library não tem um confiável).</summary>
    private static readonly TipoObra[] ComLancamentos = [TipoObra.Filme, TipoObra.Serie];

    /// <summary>Acervos que têm lançamentos e alguma fonte configurada para eles.</summary>
    public IReadOnlyList<TipoObra> Acervos() => [.. ComLancamentos.Where(t => catalogos.Any(c => c.Tipos.Contains(t)))];

    /// <summary><paramref name="tipo"/> nulo = todos os acervos com lançamentos, intercalados.</summary>
    public async Task<ResultadoLancamentos> ListarAsync(TipoObra? tipo, Guid usuarioId, CancellationToken ct)
    {
        IReadOnlyList<TipoObra> tipos = tipo is { } t ? (ComLancamentos.Contains(t) ? [t] : []) : Acervos();
        var fontes = catalogos.Where(c => tipos.Any(c.Tipos.Contains)).ToList();
        if (fontes.Count == 0)
        {
            return new ResultadoLancamentos(SituacaoExterna.NaoConfigurada, []);
        }

        using var prazo = CancellationTokenSource.CreateLinkedTokenSource(ct);
        prazo.CancelAfter(TempoMaximo);

        var tarefas = tipos.SelectMany(tp => fontes.Where(f => f.Tipos.Contains(tp)).Select(async fonte =>
        {
            try
            {
                return (Ok: true, Obras: await fonte.LancamentosAsync(tp, prazo.Token));
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                FonteFalhou(log, ex, fonte.Fonte);
                return (Ok: false, Obras: (IReadOnlyList<ObraExterna>)[]);
            }
        }));
        var respostas = await Task.WhenAll(tarefas);

        // Intercala as listas (filme, série, filme…), cada uma já na ordem de popularidade.
        var listas = respostas.Select(r => r.Obras).ToList();
        var obras = Enumerable.Range(0, listas.Count == 0 ? 0 : listas.Max(l => l.Count))
            .SelectMany(i => listas.Where(l => i < l.Count).Select(l => l[i]))
            .ToList();

        var situacao = respostas.All(r => r.Ok) ? SituacaoExterna.Ok : SituacaoExterna.Indisponivel;
        return new ResultadoLancamentos(situacao, await ComOQueJaExisteAsync(obras, usuarioId, ct));
    }

    private async Task<IReadOnlyList<Lancamento>> ComOQueJaExisteAsync(List<ObraExterna> obras, Guid usuarioId, CancellationToken ct)
    {
        if (obras.Count == 0)
        {
            return [];
        }

        var valores = obras.Select(o => o.IdExterno).Distinct().ToList();
        var locais = await db.Obras.AsNoTracking()
            .Where(o => o.StatusValidacao != StatusValidacao.Pendente || o.CriadaPor == usuarioId)
            .SelectMany(o => o.IdsExternos.Where(i => valores.Contains(i.Valor)).Select(i => new { i.Fonte, i.Valor, ObraId = o.Id }))
            .ToListAsync(ct);
        var porExterno = locais.GroupBy(l => (l.Fonte, l.Valor)).ToDictionary(g => g.Key, g => g.First().ObraId);

        var ids = porExterno.Values.ToList();
        var status = await db.Set<Registro>().AsNoTracking()
            .Where(r => r.UsuarioId == usuarioId && ids.Contains(r.ObraId))
            .Select(r => new { r.ObraId, r.Status })
            .ToDictionaryAsync(r => r.ObraId, r => r.Status, ct);

        return [.. obras.Select(o =>
        {
            Guid? obraId = porExterno.TryGetValue((o.Fonte, o.IdExterno), out var id) ? id : null;
            StatusRegistro? s = obraId is { } oid && status.TryGetValue(oid, out var st) ? st : null;
            return new Lancamento(o, obraId, s);
        })];
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Catálogo externo {Fonte} falhou nos lançamentos.")]
    private static partial void FonteFalhou(ILogger logger, Exception ex, FonteExterna fonte);
}
