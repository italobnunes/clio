using Clio.Domain;
using Clio.Domain.Acervos;
using Clio.Domain.Obras;
using Clio.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Clio.Infrastructure.Catalogo;
using Microsoft.Extensions.Logging;

namespace Clio.Infrastructure.Obras;

/// <summary>Resumo de obra para listas e avisos de duplicata.</summary>
public sealed record ObraResumo(
    Guid Id,
    TipoObra Tipo,
    string Titulo,
    string? TituloOriginal,
    int? Ano,
    StatusValidacao StatusValidacao,
    string? CreditoPrincipal,
    Guid? CapaVersao,
    string? CapaOrigem);

public abstract record ResultadoCadastroObra
{
    public sealed record Criada(Obra Obra) : ResultadoCadastroObra;
    public sealed record Invalida(Dictionary<string, string[]> Erros) : ResultadoCadastroObra;

    /// <summary>Mesmo ID externo (ex.: ISBN): é a mesma obra, não dá para criar outra.</summary>
    public sealed record Duplicada(ObraResumo? Existente) : ResultadoCadastroObra;

    /// <summary>Título e ano parecidos: pode ser a mesma obra. Quem cadastra confirma ou desiste.</summary>
    public sealed record Semelhantes(IReadOnlyList<ObraResumo> Obras) : ResultadoCadastroObra;
}

public abstract record ResultadoImportacao
{
    /// <summary>Obra criada agora a partir da fonte.</summary>
    public sealed record Criada(Obra Obra) : ResultadoImportacao;

    /// <summary>A obra já estava no catálogo (mesma fonte e ID): não duplica.</summary>
    public sealed record Existente(Obra Obra) : ResultadoImportacao;

    public sealed record NaoEncontrada : ResultadoImportacao;

    /// <summary>A fonte não está configurada, falhou ou demorou demais.</summary>
    public sealed record Indisponivel : ResultadoImportacao;

    /// <summary>A fonte não tem o mínimo para uma obra válida (ex.: série sem temporadas): cadastrar à mão.</summary>
    public sealed record Incompleta(Dictionary<string, string[]> Erros) : ResultadoImportacao;
}

/// <summary>Cadastro e consulta de obras (docs/04 §6).</summary>
public sealed partial class ServicoObras(
    ClioDbContext db,
    TimeProvider relogio,
    IEnumerable<ICatalogoExterno> catalogos,
    ILogger<ServicoObras> log)
{
    private const int MaximoSemelhantes = 10;

    public Task<List<Genero>> ListarGenerosAsync(CancellationToken ct) =>
        db.Generos.AsNoTracking().OrderBy(g => g.Nome).ToListAsync(ct);

    /// <summary>Obra visível para o usuário (validada, ou pendente criada por ele), com tudo carregado.</summary>
    public Task<Obra?> ObterAsync(Guid id, Guid usuarioId, CancellationToken ct) =>
        db.Obras.AsNoTracking()
            .Include(o => o.Creditos).ThenInclude(c => c.Pessoa)
            .Include(o => o.Generos)
            .Where(o => o.Id == id && (o.StatusValidacao == StatusValidacao.Validada || o.CriadaPor == usuarioId))
            .AsSplitQuery()
            .SingleOrDefaultAsync(ct);

    /// <summary>
    /// Obras do mesmo acervo com o mesmo título (traduzido ou original) e ano próximo
    /// (diferença de até 1, por causa de edições e estreias). Sem ano, vale só o título.
    /// </summary>
    public async Task<IReadOnlyList<ObraResumo>> BuscarSemelhantesAsync(NovaObra dados, Guid usuarioId, CancellationToken ct)
    {
        var titulos = new[] { Texto.Normalizar(dados.Titulo), Texto.Normalizar(dados.TituloOriginal) }
            .Where(t => t.Length > 0)
            .Distinct()
            .ToArray();
        if (titulos.Length == 0)
        {
            return [];
        }

        var candidatas = await Visiveis(usuarioId)
            .Where(o => o.Tipo == dados.Tipo
                && (titulos.Contains(o.TituloNormalizado)
                    || (o.TituloOriginalNormalizado != null && titulos.Contains(o.TituloOriginalNormalizado))))
            .Include(o => o.Creditos).ThenInclude(c => c.Pessoa)
            .OrderBy(o => o.Titulo)
            .Take(MaximoSemelhantes * 3)
            .AsSplitQuery()
            .ToListAsync(ct);

        return [.. candidatas
            .Where(o => dados.Ano is null || o.Ano is null || Math.Abs(o.Ano.Value - dados.Ano.Value) <= 1)
            .Take(MaximoSemelhantes)
            .Select(Resumir)];
    }

    public async Task<ResultadoCadastroObra> CadastrarAsync(NovaObra dados, bool ignorarSemelhantes, Guid usuarioId, CancellationToken ct)
    {
        var erros = ValidacaoObra.Validar(dados, relogio.GetUtcNow().Year);

        var slugs = dados.GenerosOuVazio.Distinct().ToArray();
        var generos = await db.Generos.Where(g => slugs.Contains(g.Slug)).ToListAsync(ct);
        if (generos.Count != slugs.Length)
        {
            erros["generos"] = ["Gênero desconhecido."];
        }

        if (erros.Count > 0)
        {
            return new ResultadoCadastroObra.Invalida(erros);
        }

        if (Isbn.Normalizar(dados.Isbn) is { } isbn && await ObraComIdExternoAsync(FonteExterna.Isbn, isbn, usuarioId, ct) is { } existente)
        {
            return existente;
        }

        if (!ignorarSemelhantes && await BuscarSemelhantesAsync(dados, usuarioId, ct) is { Count: > 0 } semelhantes)
        {
            return new ResultadoCadastroObra.Semelhantes(semelhantes);
        }

        var creditos = await ResolverPessoasAsync(dados.CreditosOuVazio, ct);
        var obra = Obra.CriarManual(dados, creditos, generos, usuarioId, relogio.GetUtcNow());
        db.Obras.Add(obra);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Outra requisição gravou o mesmo ISBN entre a checagem e o insert.
            return new ResultadoCadastroObra.Duplicada(null);
        }

        return new ResultadoCadastroObra.Criada(obra);
    }

    private static readonly TimeSpan TempoMaximoImportacao = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Grava no catálogo a obra escolhida num resultado externo (docs/04 §6). Depois disso ela não
    /// depende mais da fonte para aparecer. Importar de novo a mesma obra devolve a que já existe.
    /// </summary>
    public async Task<ResultadoImportacao> ImportarAsync(FonteExterna fonte, string idExterno, Guid usuarioId, CancellationToken ct)
    {
        if (await ObterPorIdExternoAsync(fonte, idExterno, ct) is { } existente)
        {
            return new ResultadoImportacao.Existente(existente);
        }

        if (catalogos.FirstOrDefault(c => c.Fonte == fonte) is not { } catalogo)
        {
            return new ResultadoImportacao.Indisponivel();
        }

        DetalheExterno? detalhe;
        using (var prazo = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            prazo.CancelAfter(TempoMaximoImportacao);
            try
            {
                detalhe = await catalogo.ObterAsync(idExterno, prazo.Token);
            }
            catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException
                or Polly.CircuitBreaker.BrokenCircuitException or Polly.Timeout.TimeoutRejectedException
                || (ex is OperationCanceledException && !ct.IsCancellationRequested))
            {
                ImportacaoFalhou(log, ex, fonte, idExterno);
                return new ResultadoImportacao.Indisponivel();
            }
        }

        if (detalhe is null)
        {
            return new ResultadoImportacao.NaoEncontrada();
        }

        var dados = detalhe.Dados;
        var erros = ValidacaoObra.Validar(dados, relogio.GetUtcNow().Year);
        if (erros.Count > 0)
        {
            return new ResultadoImportacao.Incompleta(erros);
        }

        var slugs = dados.GenerosOuVazio.Distinct().ToArray();
        var generos = await db.Generos.Where(g => slugs.Contains(g.Slug)).ToListAsync(ct);
        var creditos = await ResolverPessoasAsync(dados.CreditosOuVazio.Where(c => Texto.Limpar(c.Nome) is not null).ToList(), ct);
        var obra = Obra.CriarImportada(dados, creditos, generos, fonte, idExterno, detalhe.Capa, usuarioId, relogio.GetUtcNow());
        db.Obras.Add(obra);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Outra pessoa importou a mesma obra ao mesmo tempo.
            db.ChangeTracker.Clear();
            return await ObterPorIdExternoAsync(fonte, idExterno, ct) is { } gravada
                ? new ResultadoImportacao.Existente(gravada)
                : throw new InvalidOperationException("Importação em conflito sem obra gravada.", ex);
        }

        return new ResultadoImportacao.Criada(obra);
    }

    private Task<Obra?> ObterPorIdExternoAsync(FonteExterna fonte, string valor, CancellationToken ct) =>
        db.Obras.AsNoTracking()
            .Where(o => o.IdsExternos.Any(i => i.Fonte == fonte && i.Valor == valor))
            .Include(o => o.Creditos).ThenInclude(c => c.Pessoa)
            .Include(o => o.Generos)
            .AsSplitQuery()
            .FirstOrDefaultAsync(ct);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Importação de {Fonte} {IdExterno} falhou.")]
    private static partial void ImportacaoFalhou(ILogger logger, Exception ex, FonteExterna fonte, string idExterno);

    private async Task<ResultadoCadastroObra.Duplicada?> ObraComIdExternoAsync(FonteExterna fonte, string valor, Guid usuarioId, CancellationToken ct)
    {
        var existente = await db.Obras.AsNoTracking()
            .Where(o => o.IdsExternos.Any(i => i.Fonte == fonte && i.Valor == valor))
            .Include(o => o.Creditos).ThenInclude(c => c.Pessoa)
            .AsSplitQuery()
            .FirstOrDefaultAsync(ct);

        if (existente is null)
        {
            return null;
        }

        // Se a obra existente é pendente de outra pessoa, avisa sem revelar qual é.
        return new ResultadoCadastroObra.Duplicada(existente.VisivelPara(usuarioId) ? Resumir(existente) : null);
    }

    /// <summary>Reaproveita a pessoa de mesmo nome (sem acento/caixa); senão, cria.</summary>
    private async Task<List<(Pessoa, PapelCredito)>> ResolverPessoasAsync(IReadOnlyList<NovoCredito> creditos, CancellationToken ct)
    {
        var nomes = creditos.Select(c => Texto.Normalizar(c.Nome)).Distinct().ToArray();
        var existentes = await db.Pessoas
            .Where(p => nomes.Contains(p.NomeNormalizado))
            .ToListAsync(ct);

        var porNome = existentes
            .GroupBy(p => p.NomeNormalizado)
            .ToDictionary(g => g.Key, g => g.First());

        var resultado = new List<(Pessoa, PapelCredito)>();
        foreach (var credito in creditos)
        {
            var chave = Texto.Normalizar(credito.Nome);
            if (!porNome.TryGetValue(chave, out var pessoa))
            {
                pessoa = Pessoa.Criar(credito.Nome!);
                db.Pessoas.Add(pessoa);
                porNome[chave] = pessoa;
            }

            resultado.Add((pessoa, credito.Papel));
        }

        return resultado;
    }

    private IQueryable<Obra> Visiveis(Guid usuarioId) =>
        db.Obras.AsNoTracking().Where(o => o.StatusValidacao == StatusValidacao.Validada || o.CriadaPor == usuarioId);

    public static ObraResumo Resumir(Obra o) => new(
        o.Id, o.Tipo, o.Titulo, o.TituloOriginal, o.Ano, o.StatusValidacao,
        o.Creditos.OrderBy(c => c.Ordem).Select(c => c.Pessoa.Nome).FirstOrDefault(),
        o.CapaVersao,
        o.CapaOrigem);
}
