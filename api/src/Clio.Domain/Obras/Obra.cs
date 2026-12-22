using Clio.Domain.Acervos;

namespace Clio.Domain.Obras;

/// <summary>
/// Livro, filme ou série no catálogo compartilhado (docs/07 §Catálogo). Depois de gravada,
/// a obra não depende de fonte externa nenhuma para ser exibida.
/// </summary>
public sealed class Obra
{
    private readonly List<Temporada> _temporadas = [];
    private readonly List<Credito> _creditos = [];
    private readonly List<Genero> _generos = [];
    private readonly List<IdExterno> _idsExternos = [];

    private Obra() { } // EF Core

    public Guid Id { get; private set; }
    public TipoObra Tipo { get; private set; }
    public string Titulo { get; private set; } = "";
    public string? TituloOriginal { get; private set; }
    public int? Ano { get; private set; }
    public string? Sinopse { get; private set; }

    /// <summary>Livros: páginas da edição de referência (cada ciclo pode ajustar o seu).</summary>
    public int? TotalPaginas { get; private set; }

    /// <summary>Filmes: duração em minutos.</summary>
    public int? DuracaoMin { get; private set; }

    /// <summary>Obras seriadas: em andamento, finalizada…</summary>
    public SituacaoPublicacao? SituacaoPublicacao { get; private set; }

    public StatusValidacao StatusValidacao { get; private set; }

    /// <summary>Usuário que cadastrou (null para obras vindas de catálogo externo).</summary>
    public Guid? CriadaPor { get; private set; }

    /// <summary>Versão da capa enviada (as variantes ficam em capas/{obra}/{versão}/); nula sem capa.</summary>
    public Guid? CapaVersao { get; private set; }

    /// <summary>Capa no catálogo de origem (TMDB, Open Library), carregada de lá. Vale quando não há capa enviada.</summary>
    public string? CapaOrigem { get; private set; }

    /// <summary>
    /// Quando os dados vieram do catálogo de origem. O TMDB não permite guardar dados por mais
    /// de 6 meses: obras importadas precisam ser atualizadas antes disso (docs/10 §3.5).
    /// </summary>
    public DateTimeOffset? SincronizadaEm { get; private set; }

    public DateTimeOffset CriadaEm { get; private set; }

    /// <summary>Formas comparáveis dos títulos, para achar duplicatas.</summary>
    public string TituloNormalizado { get; private set; } = "";
    public string? TituloOriginalNormalizado { get; private set; }

    public IReadOnlyList<Temporada> Temporadas => _temporadas;
    public IReadOnlyList<Credito> Creditos => _creditos;
    public IReadOnlyList<Genero> Generos => _generos;
    public IReadOnlyList<IdExterno> IdsExternos => _idsExternos;

    public int TotalEpisodios => _temporadas.Sum(t => t.TotalEpisodios);

    /// <summary>
    /// Cria uma obra cadastrada à mão. Os dados já devem ter passado por
    /// <see cref="ValidacaoObra.Validar"/>; pessoas e gêneros já resolvidos pelo chamador.
    /// </summary>
    public static Obra CriarManual(
        NovaObra dados,
        IReadOnlyList<(Pessoa Pessoa, PapelCredito Papel)> creditos,
        IReadOnlyList<Genero> generos,
        Guid criadaPor,
        DateTimeOffset agora)
    {
        var titulo = Texto.Limpar(dados.Titulo) ?? throw new ArgumentException("Título é obrigatório.", nameof(dados));
        var tituloOriginal = Texto.Limpar(dados.TituloOriginal);
        if (tituloOriginal is not null && Texto.Normalizar(tituloOriginal) == Texto.Normalizar(titulo))
        {
            tituloOriginal = null; // igual ao título: não repete
        }

        var obra = new Obra
        {
            Id = Guid.CreateVersion7(),
            Tipo = dados.Tipo,
            Titulo = titulo,
            TituloOriginal = tituloOriginal,
            Ano = dados.Ano,
            Sinopse = Texto.Limpar(dados.Sinopse),
            TotalPaginas = dados.TotalPaginas,
            DuracaoMin = dados.DuracaoMin,
            SituacaoPublicacao = dados.SituacaoPublicacao,
            StatusValidacao = StatusValidacao.Pendente,
            CriadaPor = criadaPor,
            CriadaEm = agora,
            TituloNormalizado = Texto.Normalizar(titulo),
            TituloOriginalNormalizado = tituloOriginal is null ? null : Texto.Normalizar(tituloOriginal),
        };

        obra._temporadas.AddRange(dados.TemporadasOuVazio
            .OrderBy(t => t.Numero)
            .Select(t => new Temporada(t.Numero, t.TotalEpisodios, Texto.Limpar(t.Titulo), t.DuracaoMediaEpisodioMin)));

        var ordem = 0;
        foreach (var (pessoa, papel) in creditos.DistinctBy(c => (c.Pessoa.Id, c.Papel)))
        {
            obra._creditos.Add(new Credito(pessoa, papel, ordem++));
        }

        obra._generos.AddRange(generos.DistinctBy(g => g.Id));

        if (Isbn.Normalizar(dados.Isbn) is { } isbn)
        {
            obra._idsExternos.Add(new IdExterno(FonteExterna.Isbn, isbn));
        }

        return obra;
    }

    /// <summary>
    /// Quem pode trocar a capa: quem cadastrou, enquanto a obra está pendente. Em obra validada,
    /// a troca passa pela moderação (fase 3).
    /// </summary>
    public bool PodeEditarCapa(Guid usuarioId) => StatusValidacao == StatusValidacao.Pendente && CriadaPor == usuarioId;

    /// <summary>Troca a capa; devolve a versão anterior, para apagar as variantes antigas.</summary>
    public Guid? DefinirCapa(Guid? versao)
    {
        var anterior = CapaVersao;
        CapaVersao = versao;
        return anterior;
    }

    /// <summary>
    /// Obra trazida de um catálogo externo (docs/04 §6): os dados vêm de uma fonte confiável, então
    /// ela já nasce validada e visível para todos. O ID na fonte impede importar a mesma obra duas vezes.
    /// </summary>
    public static Obra CriarImportada(
        NovaObra dados,
        IReadOnlyList<(Pessoa Pessoa, PapelCredito Papel)> creditos,
        IReadOnlyList<Genero> generos,
        FonteExterna fonte,
        string idExterno,
        string? capaOrigem,
        Guid importadaPor,
        DateTimeOffset agora)
    {
        var obra = CriarManual(dados, creditos, generos, importadaPor, agora);
        obra.StatusValidacao = StatusValidacao.Validada;
        obra._idsExternos.Add(new IdExterno(fonte, idExterno));
        obra.CapaOrigem = capaOrigem;
        obra.SincronizadaEm = agora;
        return obra;
    }

    /// <summary>
    /// Atualiza uma obra importada com os dados atuais da fonte (docs/10 §3.5: o TMDB só permite
    /// guardar os dados por 6 meses). O que a fonte deixar de informar fica como estava. Temporadas
    /// nunca somem e o total de episódios só cresce, para não desfazer o progresso de ninguém.
    /// Devolve se apareceram episódios ou temporadas novas.
    /// </summary>
    public bool Sincronizar(
        NovaObra dados,
        IReadOnlyList<(Pessoa Pessoa, PapelCredito Papel)> creditos,
        IReadOnlyList<Genero> generos,
        string? capaOrigem,
        DateTimeOffset agora)
    {
        var titulo = Texto.Limpar(dados.Titulo) ?? throw new ArgumentException("Título é obrigatório.", nameof(dados));
        var tituloOriginal = Texto.Limpar(dados.TituloOriginal);
        if (tituloOriginal is not null && Texto.Normalizar(tituloOriginal) == Texto.Normalizar(titulo))
        {
            tituloOriginal = null;
        }

        Titulo = titulo;
        TituloNormalizado = Texto.Normalizar(titulo);
        TituloOriginal = tituloOriginal;
        TituloOriginalNormalizado = tituloOriginal is null ? null : Texto.Normalizar(tituloOriginal);
        Ano = dados.Ano ?? Ano;
        Sinopse = Texto.Limpar(dados.Sinopse) ?? Sinopse;
        TotalPaginas = dados.TotalPaginas ?? TotalPaginas;
        DuracaoMin = dados.DuracaoMin ?? DuracaoMin;
        SituacaoPublicacao = dados.SituacaoPublicacao ?? SituacaoPublicacao;
        CapaOrigem = capaOrigem ?? CapaOrigem;

        var episodiosAntes = TotalEpisodios;
        foreach (var nova in dados.TemporadasOuVazio)
        {
            if (_temporadas.Find(t => t.Numero == nova.Numero) is { } existente)
            {
                existente.Atualizar(nova.TotalEpisodios, Texto.Limpar(nova.Titulo), nova.DuracaoMediaEpisodioMin);
            }
            else
            {
                _temporadas.Add(new Temporada(nova.Numero, nova.TotalEpisodios, Texto.Limpar(nova.Titulo), nova.DuracaoMediaEpisodioMin));
            }
        }

        // Créditos e gêneros seguem a fonte. Os que continuam são mantidos (só muda a ordem),
        // para o EF não apagar e recriar a mesma linha.
        var desejados = creditos.DistinctBy(c => (c.Pessoa.Id, c.Papel)).ToList();
        _creditos.RemoveAll(c => !desejados.Exists(d => d.Pessoa.Id == c.PessoaId && d.Papel == c.Papel));
        for (var ordem = 0; ordem < desejados.Count; ordem++)
        {
            var (pessoa, papel) = desejados[ordem];
            if (_creditos.Find(c => c.PessoaId == pessoa.Id && c.Papel == papel) is { } existente)
            {
                existente.Reordenar(ordem);
            }
            else
            {
                _creditos.Add(new Credito(pessoa, papel, ordem));
            }
        }

        _generos.RemoveAll(g => !generos.Any(n => n.Id == g.Id));
        _generos.AddRange(generos.DistinctBy(g => g.Id).Where(n => !_generos.Exists(g => g.Id == n.Id)));

        SincronizadaEm = agora;
        return TotalEpisodios > episodiosAntes;
    }

    /// <summary>Quem pode ver: obras validadas para todos; pendentes e rejeitadas só para quem criou.</summary>
    public bool VisivelPara(Guid usuarioId) =>
        StatusValidacao == StatusValidacao.Validada || CriadaPor == usuarioId;
}
