using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Clio.Domain.Acervos;
using Clio.Domain.Biblioteca;
using Clio.Domain.Contas;
using Clio.Domain.Obras;
using Clio.Infrastructure.Autenticacao;
using Clio.Infrastructure.Email;
using Clio.Infrastructure.Identity;
using Clio.Infrastructure.Jobs;
using Clio.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Clio.Infrastructure.Contas;

/// <summary>
/// Exportar dados (docs/04 §8): um job monta um ZIP com tudo da pessoa em JSON e em planilhas
/// CSV, e avisa por e-mail. O download exige estar conectado com a mesma conta.
/// </summary>
public sealed partial class ServicoExportacao(
    ClioDbContext db,
    UserManager<Usuario> usuarios,
    IFilaJobs fila,
    IEnviadorEmail email,
    IOptions<OpcoesAutenticacao> opcoes,
    TimeProvider relogio,
    ILogger<ServicoExportacao> logger)
{
    /// <summary>Um pedido ainda em preparo é reaproveitado, para não enfileirar o mesmo trabalho.</summary>
    private static readonly TimeSpan JanelaPedidoAberto = TimeSpan.FromHours(1);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
    };

    public async Task<Exportacao> PedirAsync(Guid usuarioId, CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        var aberta = await db.Exportacoes
            .Where(e => e.UsuarioId == usuarioId && e.ProntaEm == null && e.PedidaEm > agora - JanelaPedidoAberto)
            .OrderByDescending(e => e.PedidaEm)
            .FirstOrDefaultAsync(ct);
        if (aberta is not null)
        {
            return aberta;
        }

        var exportacao = Exportacao.Nova(usuarioId, agora);
        db.Exportacoes.Add(exportacao);
        await db.SaveChangesAsync(ct);
        fila.Enfileirar<ServicoExportacao>(s => s.GerarAsync(exportacao.Id, CancellationToken.None));
        return exportacao;
    }

    /// <summary>O pedido mais recente, sem o arquivo.</summary>
    public Task<Exportacao?> UltimaAsync(Guid usuarioId, CancellationToken ct) =>
        db.Exportacoes.AsNoTracking()
            .Where(e => e.UsuarioId == usuarioId)
            .OrderByDescending(e => e.PedidaEm)
            .Select(e => Exportacao.Resumo(e.Id, e.UsuarioId, e.PedidaEm, e.ProntaEm, e.ExpiraEm, e.Tamanho))
            .FirstOrDefaultAsync(ct);

    /// <summary>O ZIP, se for da pessoa, estiver pronto e não tiver expirado.</summary>
    public async Task<byte[]?> ArquivoAsync(Guid usuarioId, Guid id, CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        return await db.Exportacoes.AsNoTracking()
            .Where(e => e.Id == id && e.UsuarioId == usuarioId && e.ProntaEm != null && e.ExpiraEm > agora)
            .Select(e => e.Arquivo)
            .SingleOrDefaultAsync(ct);
    }

    /// <summary>Job: monta o ZIP e avisa por e-mail. Se a conta sumiu nesse meio-tempo, não faz nada.</summary>
    public async Task GerarAsync(Guid exportacaoId, CancellationToken ct)
    {
        var exportacao = await db.Exportacoes.SingleOrDefaultAsync(e => e.Id == exportacaoId, ct);
        var usuario = exportacao is null ? null : await usuarios.FindByIdAsync(exportacao.UsuarioId.ToString());
        if (exportacao is null || exportacao.Pronta || usuario is null)
        {
            return;
        }

        var dados = await ColetarAsync(usuario, ct);
        exportacao.Concluir(Compactar(dados), relogio.GetUtcNow());
        await db.SaveChangesAsync(ct);

        try
        {
            var link = $"{opcoes.Value.UrlWeb.TrimEnd('/')}/configuracoes/exportacao/{exportacao.Id}";
            await email.EnviarAsync(ModelosEmail.ExportacaoPronta(usuario.Email!, dados.Conta.NomeExibicao, link, Exportacao.DiasDisponivel), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // O arquivo está pronto mesmo assim: a tela de Configurações mostra o download.
            LogFalhaAviso(logger, ex, exportacao.Id);
        }
    }

    /// <summary>Job recorrente: apaga arquivos expirados e pedidos que nunca ficaram prontos.</summary>
    public async Task LimparAsync(CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        await db.Exportacoes
            .Where(e => e.ExpiraEm < agora || (e.ProntaEm == null && e.PedidaEm < agora.AddDays(-1)))
            .ExecuteDeleteAsync(ct);
    }

    // ---------- Conteúdo ----------

    internal sealed record ContaExportada(string Email, string NomeExibicao, string FusoHorario, DateTimeOffset CriadaEm, bool TemSenha, IReadOnlyList<string> LoginsVinculados);

    internal sealed record ObraExportada(Guid Id, TipoObra Tipo, string Titulo, string? TituloOriginal, int? Ano);

    internal sealed record CicloExportado(
        int Numero, DateOnly? Inicio, PrecisaoData? InicioPrecisao, DateOnly? Fim, PrecisaoData? FimPrecisao,
        ModoProgresso ModoProgresso, int ProgressoAtual, int? TotalPersonalizado, DateOnly? EmDiaDesde,
        IReadOnlyList<string> OndeConsumiu, string? MotivoAbandono);

    internal sealed record EventoExportado(int Ciclo, StatusRegistro? De, StatusRegistro Para, DateTimeOffset Em);

    internal sealed record ProgressoExportado(int Ciclo, DateTimeOffset Em, ModoProgresso Modo, int Valor, int? Delta);

    internal sealed record AnotacaoExportada(
        int Ciclo, TipoAnotacao Tipo, string Texto, bool Spoiler, ModoProgresso? AncoraModo, int? AncoraValor,
        VisibilidadeAnotacao Visibilidade, DateTimeOffset CriadaEm, DateTimeOffset? EditadaEm);

    internal sealed record RegistroExportado(
        ObraExportada Obra, StatusRegistro Status, decimal? Nota, bool Favorito, DateTimeOffset CriadoEm, DateTimeOffset AtualizadoEm,
        IReadOnlyList<CicloExportado> Ciclos, IReadOnlyList<EventoExportado> Eventos, IReadOnlyList<ProgressoExportado> Progresso,
        IReadOnlyList<AnotacaoExportada> Anotacoes);

    internal sealed record MetaExportada(int Ano, TipoObra Acervo, int Alvo);

    internal sealed record ObraCriadaExportada(Guid Id, TipoObra Tipo, string Titulo, int? Ano, StatusValidacao StatusValidacao);

    internal sealed record DadosExportados(
        DateTimeOffset GeradoEm, ContaExportada Conta, object Preferencias, IReadOnlyList<RegistroExportado> Registros,
        IReadOnlyList<MetaExportada> Metas, IReadOnlyList<ObraCriadaExportada> ObrasCadastradas);

    private async Task<DadosExportados> ColetarAsync(Usuario usuario, CancellationToken ct)
    {
        var id = usuario.Id;
        var perfil = await db.Perfis.AsNoTracking().SingleAsync(p => p.UsuarioId == id, ct);
        var preferencias = await db.Preferencias.AsNoTracking().SingleOrDefaultAsync(p => p.UsuarioId == id, ct) ?? Preferencias.Padrao(id);
        var logins = await usuarios.GetLoginsAsync(usuario);

        var registros = await db.Set<Registro>().AsNoTracking().AsSplitQuery()
            .Where(r => r.UsuarioId == id)
            .Include(r => r.Ciclos).Include(r => r.Eventos).Include(r => r.Progresso)
            .OrderBy(r => r.CriadoEm)
            .ToListAsync(ct);
        var obraIds = registros.Select(r => r.ObraId).ToList();
        var obras = await db.Obras.AsNoTracking().Where(o => obraIds.Contains(o.Id)).ToDictionaryAsync(o => o.Id, ct);
        var registroIds = registros.Select(r => r.Id).ToList();
        var anotacoes = (await db.Anotacoes.AsNoTracking().Where(a => registroIds.Contains(a.RegistroId)).OrderBy(a => a.CriadaEm).ToListAsync(ct))
            .ToLookup(a => a.RegistroId);

        var lista = registros.Select(r =>
        {
            var numero = r.Ciclos.ToDictionary(c => c.Id, c => c.Numero);
            var o = obras[r.ObraId];
            return new RegistroExportado(
                new ObraExportada(o.Id, o.Tipo, o.Titulo, o.TituloOriginal, o.Ano),
                r.Status, r.Nota, r.Favorito, r.CriadoEm, r.AtualizadoEm,
                [.. r.Ciclos.OrderBy(c => c.Numero).Select(c => new CicloExportado(
                    c.Numero, c.InicioData, c.InicioPrecisao, c.FimData, c.FimPrecisao, c.ModoProgresso, c.ProgressoAtual,
                    c.TotalPersonalizado, c.EmDiaDesde, c.OndeConsumiu, c.MotivoAbandono))],
                [.. r.Eventos.OrderBy(e => e.Em).Select(e => new EventoExportado(numero.GetValueOrDefault(e.CicloId), e.De, e.Para, e.Em))],
                [.. r.Progresso.OrderBy(p => p.Em).Select(p => new ProgressoExportado(numero.GetValueOrDefault(p.CicloId), p.Em, p.Modo, p.Valor, p.Delta))],
                [.. anotacoes[r.Id].Select(a => new AnotacaoExportada(
                    numero.GetValueOrDefault(a.CicloId), a.Tipo, a.Texto, a.Spoiler, a.AncoraModo, a.AncoraValor, a.Visibilidade, a.CriadaEm, a.EditadaEm))]);
        }).ToList();

        var metas = await db.Metas.AsNoTracking().Where(m => m.UsuarioId == id).OrderBy(m => m.Ano).ThenBy(m => m.Acervo)
            .Select(m => new MetaExportada(m.Ano, m.Acervo, m.Alvo)).ToListAsync(ct);
        var cadastradas = await db.Obras.AsNoTracking().Where(o => o.CriadaPor == id).OrderBy(o => o.Titulo)
            .Select(o => new ObraCriadaExportada(o.Id, o.Tipo, o.Titulo, o.Ano, o.StatusValidacao)).ToListAsync(ct);

        return new DadosExportados(
            relogio.GetUtcNow(),
            new ContaExportada(usuario.Email!, perfil.NomeExibicao, perfil.FusoHorario, usuario.CriadoEm,
                await usuarios.HasPasswordAsync(usuario), [.. logins.Select(l => l.LoginProvider.ToLowerInvariant())]),
            new { preferencias.Tema, preferencias.ModoSpoiler },
            lista, metas, cadastradas);
    }

    internal static byte[] Compactar(DadosExportados dados)
    {
        using var memoria = new MemoryStream();
        using (var zip = new ZipArchive(memoria, ZipArchiveMode.Create, leaveOpen: true))
        {
            Escrever(zip, "clio.json", JsonSerializer.Serialize(dados, Json));
            Escrever(zip, "registros.csv", Csv(
                ["obra", "tipo", "titulo_original", "ano", "status", "nota", "favorito", "na_biblioteca_desde"],
                dados.Registros.Select(r => new object?[]
                {
                    r.Obra.Titulo, Codigo(r.Obra.Tipo), r.Obra.TituloOriginal, r.Obra.Ano, Codigo(r.Status), r.Nota, r.Favorito, r.CriadoEm,
                })));
            Escrever(zip, "ciclos.csv", Csv(
                ["obra", "ciclo", "inicio", "inicio_precisao", "fim", "fim_precisao", "progresso", "modo", "onde_consumiu", "motivo_abandono"],
                dados.Registros.SelectMany(r => r.Ciclos.Select(c => new object?[]
                {
                    r.Obra.Titulo, c.Numero, c.Inicio, Codigo(c.InicioPrecisao), c.Fim, Codigo(c.FimPrecisao), c.ProgressoAtual,
                    Codigo(c.ModoProgresso), string.Join(" | ", c.OndeConsumiu), c.MotivoAbandono,
                }))));
            Escrever(zip, "anotacoes.csv", Csv(
                ["obra", "ciclo", "tipo", "texto", "spoiler", "ancora_modo", "ancora_valor", "criada_em"],
                dados.Registros.SelectMany(r => r.Anotacoes.Select(a => new object?[]
                {
                    r.Obra.Titulo, a.Ciclo, Codigo(a.Tipo), a.Texto, a.Spoiler, Codigo(a.AncoraModo), a.AncoraValor, a.CriadaEm,
                }))));
            Escrever(zip, "metas.csv", Csv(["ano", "acervo", "alvo"], dados.Metas.Select(m => new object?[] { m.Ano, Codigo(m.Acervo), m.Alvo })));
        }

        return memoria.ToArray();
    }

    private static void Escrever(ZipArchive zip, string nome, string conteudo)
    {
        using var saida = zip.CreateEntry(nome, CompressionLevel.Optimal).Open();
        // BOM: o Excel abre o CSV em UTF-8 com acentos certos.
        var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: nome.EndsWith(".csv", StringComparison.Ordinal)).GetPreamble()
            .Concat(Encoding.UTF8.GetBytes(conteudo)).ToArray();
        saida.Write(bytes);
    }

    /// <summary>CSV no padrão RFC 4180: vírgula, aspas quando preciso, datas ISO.</summary>
    internal static string Csv(IReadOnlyList<string> cabecalho, IEnumerable<object?[]> linhas)
    {
        var sb = new StringBuilder();
        sb.AppendJoin(',', cabecalho).Append("\r\n");
        foreach (var linha in linhas)
        {
            sb.AppendJoin(',', linha.Select(Campo)).Append("\r\n");
        }

        return sb.ToString();
    }

    private static string Campo(object? valor)
    {
        var texto = valor switch
        {
            null => "",
            bool b => b ? "sim" : "nao",
            DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            DateTimeOffset d => d.ToString("yyyy-MM-ddTHH:mm:ssK", CultureInfo.InvariantCulture),
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => valor.ToString() ?? "",
        };
        return texto.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{texto.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : texto;
    }

    private static string? Codigo<T>(T? valor)
        where T : struct, Enum => valor is { } v ? JsonNamingPolicy.SnakeCaseLower.ConvertName(v.ToString()) : null;

    private static string Codigo<T>(T valor)
        where T : struct, Enum => JsonNamingPolicy.SnakeCaseLower.ConvertName(valor.ToString());

    [LoggerMessage(Level = LogLevel.Error, Message = "Exportação {Id} pronta, mas o aviso por e-mail falhou.")]
    private static partial void LogFalhaAviso(ILogger logger, Exception ex, Guid id);
}
