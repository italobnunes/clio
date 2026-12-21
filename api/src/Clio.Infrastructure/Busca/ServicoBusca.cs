using System.Data.Common;
using Clio.Domain;
using Clio.Domain.Acervos;
using Clio.Domain.Obras;
using Clio.Infrastructure.Catalogo;
using Clio.Infrastructure.Obras;
using Clio.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;

namespace Clio.Infrastructure.Busca;

/// <summary>Estado das fontes externas numa busca.</summary>
public enum SituacaoExterna
{
    /// <summary>Nenhuma fonte configurada para os acervos buscados: só o catálogo local.</summary>
    NaoConfigurada = 1,
    Ok = 2,

    /// <summary>Alguma fonte falhou ou demorou demais; os resultados locais vêm assim mesmo.</summary>
    Indisponivel = 3,
}

public sealed record ResultadoBusca(
    string Termo,
    IReadOnlyList<ObraResumo> Obras,
    SituacaoExterna SituacaoExterna,
    IReadOnlyList<ObraExterna> ObrasExternas);

/// <summary>
/// Busca global (docs/03 §2.4, entrega 1.3) sobre o catálogo local, com tolerância a
/// acento e caixa (o termo passa pela mesma normalização dos títulos gravados) e a erro
/// de digitação (trigramas do pg_trgm). Casa por título, título original ou nome de quem assina.
/// </summary>
public sealed partial class ServicoBusca(
    ClioDbContext db,
    IEnumerable<ICatalogoExterno> catalogos,
    ILogger<ServicoBusca> log)
{
    public const int TermoMinimo = 2;
    public const int TermoMaximo = 100;
    public const int Limite = 30;
    private static readonly TimeSpan TempoMaximoExterno = TimeSpan.FromSeconds(4);

    public async Task<ResultadoBusca> BuscarAsync(string termo, TipoObra? tipo, Guid usuarioId, CancellationToken ct)
    {
        var normalizado = Texto.Normalizar(termo);
        var limpo = Texto.Limpar(termo) ?? "";

        var externas = BuscarExternoAsync(limpo, tipo, ct);
        var ids = await BuscarIdsLocaisAsync(normalizado, tipo, usuarioId, ct);

        var obras = await db.Obras.AsNoTracking()
            .Where(o => ids.Contains(o.Id))
            .Include(o => o.Creditos).ThenInclude(c => c.Pessoa)
            .AsSplitQuery()
            .ToListAsync(ct);
        var ordem = ids.Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i);

        var (situacao, encontradas) = await externas;
        var novas = await SemAsJaGravadasAsync(encontradas, ct);

        return new ResultadoBusca(
            limpo,
            [.. obras.OrderBy(o => ordem[o.Id]).Select(ServicoObras.Resumir)],
            situacao,
            novas);
    }

    /// <summary>
    /// Ids das obras visíveis que casam com o termo, da mais à menos relevante. Termos
    /// curtos casam por trecho (LIKE); a partir de 3 letras, também por semelhança (<c>&lt;%</c>).
    /// O texto normalizado só tem letras, dígitos e espaços: não há curinga de LIKE a escapar.
    /// </summary>
    private async Task<List<Guid>> BuscarIdsLocaisAsync(string termo, TipoObra? tipo, Guid usuarioId, CancellationToken ct)
    {
        if (termo.Length < TermoMinimo)
        {
            return [];
        }

        const string sql = """
            WITH candidatas AS (
                SELECT o.id, o.titulo,
                    GREATEST(
                        word_similarity(@termo, o.titulo_normalizado),
                        word_similarity(@termo, coalesce(o.titulo_original_normalizado, '')),
                        coalesce((
                            SELECT max(word_similarity(@termo, p.nome_normalizado))
                            FROM obra_creditos c JOIN pessoas p ON p.id = c.pessoa_id
                            WHERE c.obra_id = o.id), 0) * 0.9)
                    + CASE
                        WHEN o.titulo_normalizado = @termo OR o.titulo_original_normalizado = @termo THEN 1
                        WHEN o.titulo_normalizado LIKE @termo || '%' THEN 0.5
                        ELSE 0
                      END AS relevancia
                FROM obras o
                WHERE (o.status_validacao = 'validada' OR o.criada_por = @usuario)
                  AND (@tipo::text IS NULL OR o.tipo = @tipo)
                  AND (
                        o.titulo_normalizado LIKE '%' || @termo || '%'
                     OR o.titulo_original_normalizado LIKE '%' || @termo || '%'
                     OR (length(@termo) >= 3 AND (@termo <% o.titulo_normalizado OR @termo <% o.titulo_original_normalizado))
                     OR EXISTS (
                            SELECT 1 FROM obra_creditos c JOIN pessoas p ON p.id = c.pessoa_id
                            WHERE c.obra_id = o.id
                              AND (p.nome_normalizado LIKE '%' || @termo || '%'
                                   OR (length(@termo) >= 3 AND @termo <% p.nome_normalizado))))
            )
            SELECT id FROM candidatas
            ORDER BY relevancia DESC, titulo
            LIMIT @limite
            """;

        var conexao = db.Database.GetDbConnection();
        var abriu = conexao.State != System.Data.ConnectionState.Open;
        if (abriu)
        {
            await conexao.OpenAsync(ct);
        }

        try
        {
            await using var comando = conexao.CreateCommand();
            comando.CommandText = sql;
            comando.Parameters.Add(new NpgsqlParameter("termo", NpgsqlDbType.Text) { Value = termo });
            comando.Parameters.Add(new NpgsqlParameter("usuario", NpgsqlDbType.Uuid) { Value = usuarioId });
            comando.Parameters.Add(new NpgsqlParameter("tipo", NpgsqlDbType.Text)
            {
                Value = tipo is { } t ? ConversorEnumTexto<TipoObra>.ParaTexto(t) : DBNull.Value,
            });
            comando.Parameters.Add(new NpgsqlParameter("limite", NpgsqlDbType.Integer) { Value = Limite });

            var ids = new List<Guid>();
            await using DbDataReader leitor = await comando.ExecuteReaderAsync(ct);
            while (await leitor.ReadAsync(ct))
            {
                ids.Add(leitor.GetGuid(0));
            }

            return ids;
        }
        finally
        {
            if (abriu)
            {
                await conexao.CloseAsync();
            }
        }
    }

    /// <summary>Consulta as fontes externas dos acervos buscados, em paralelo e com prazo. Falha não derruba a busca.</summary>
    private async Task<(SituacaoExterna, IReadOnlyList<ObraExterna>)> BuscarExternoAsync(string termo, TipoObra? tipo, CancellationToken ct)
    {
        var fontes = catalogos.Where(c => tipo is null || c.Tipos.Contains(tipo.Value)).ToList();
        if (fontes.Count == 0 || termo.Length < TermoMinimo)
        {
            return (SituacaoExterna.NaoConfigurada, []);
        }

        using var prazo = CancellationTokenSource.CreateLinkedTokenSource(ct);
        prazo.CancelAfter(TempoMaximoExterno);

        var tarefas = fontes.Select(async fonte =>
        {
            try
            {
                return (Ok: true, Obras: await fonte.BuscarAsync(termo, tipo, prazo.Token));
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                FonteExternaFalhou(log, ex, fonte.Fonte);
                return (Ok: false, Obras: (IReadOnlyList<ObraExterna>)[]);
            }
        });

        var respostas = await Task.WhenAll(tarefas);
        var obras = respostas
            .SelectMany(r => r.Obras)
            .Where(o => tipo is null || o.Tipo == tipo)
            .ToList();
        return (respostas.All(r => r.Ok) ? SituacaoExterna.Ok : SituacaoExterna.Indisponivel, obras);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Catálogo externo {Fonte} falhou na busca.")]
    private static partial void FonteExternaFalhou(ILogger logger, Exception ex, FonteExterna fonte);

    /// <summary>Tira das externas as que já estão no catálogo local (mesma fonte e ID).</summary>
    private async Task<IReadOnlyList<ObraExterna>> SemAsJaGravadasAsync(IReadOnlyList<ObraExterna> externas, CancellationToken ct)
    {
        if (externas.Count == 0)
        {
            return externas;
        }

        var valores = externas.Select(e => e.IdExterno).Distinct().ToList();
        var gravadas = await db.Obras.AsNoTracking()
            .SelectMany(o => o.IdsExternos)
            .Where(i => valores.Contains(i.Valor))
            .Select(i => new { i.Fonte, i.Valor })
            .ToListAsync(ct);

        var conjunto = gravadas.Select(g => (g.Fonte, g.Valor)).ToHashSet();
        return [.. externas.Where(e => !conjunto.Contains((e.Fonte, e.IdExterno)))];
    }
}
