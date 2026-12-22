namespace Clio.Infrastructure.Catalogo;

/// <summary>Catálogos externos (docs/10 §3.5). Cada fonte só é usada se estiver configurada.</summary>
public sealed class OpcoesCatalogos
{
    public const string Secao = "Catalogos";

    public OpcoesTmdb Tmdb { get; set; } = new();

    public OpcoesOpenLibrary OpenLibrary { get; set; } = new();

    /// <summary>Quanto tempo uma busca externa fica em cache (mesma fonte, acervo e termo).</summary>
    public int MinutosCacheBusca { get; set; } = 10;

    /// <summary>Janela do trilho Lançamentos: estreias dos últimos N dias.</summary>
    public int DiasLancamentos { get; set; } = 60;

    /// <summary>Quanto tempo os lançamentos ficam em cache (a lista muda pouco ao longo do dia).</summary>
    public int MinutosCacheLancamentos { get; set; } = 360;

    /// <summary>
    /// Idade máxima dos dados de uma obra importada do TMDB antes do job atualizar. Os termos
    /// permitem guardar por 6 meses; 150 dias deixa um mês de folga para falhas da fonte.
    /// </summary>
    public int DiasMaximosSemSincronizar { get; set; } = 150;

    /// <summary>Séries em andamento são atualizadas com mais frequência, porque ganham episódios.</summary>
    public int DiasSincronizacaoSeriesEmAndamento { get; set; } = 7;

    /// <summary>Obras atualizadas por execução do job (sequenciais, bem abaixo do limite do TMDB).</summary>
    public int LoteSincronizacao { get; set; } = 300;
}

public sealed class OpcoesTmdb
{
    /// <summary>Token de leitura da API (v4, "API Read Access Token"). Vazio = TMDB desligado. Nunca no repositório.</summary>
    public string TokenLeitura { get; set; } = "";

    public string UrlApi { get; set; } = "https://api.themoviedb.org/3/";

    public string UrlImagens { get; set; } = "https://image.tmdb.org/t/p/";

    public string Idioma { get; set; } = "pt-BR";

    public bool Configurado => !string.IsNullOrWhiteSpace(TokenLeitura);
}

public sealed class OpcoesOpenLibrary
{
    public bool Ativo { get; set; } = true;

    public string UrlApi { get; set; } = "https://openlibrary.org/";

    public string UrlCapas { get; set; } = "https://covers.openlibrary.org/";

    /// <summary>
    /// Contato (e-mail ou site) no User-Agent. A Open Library pede para quem faz uso frequente
    /// se identificar, e triplica o limite (de 1 para 3 requisições por segundo).
    /// </summary>
    public string Contato { get; set; } = "";
}
