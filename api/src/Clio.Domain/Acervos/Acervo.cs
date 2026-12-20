namespace Clio.Domain.Acervos;

/// <summary>Unidades em que o progresso de um ciclo pode ser registrado.</summary>
public enum ModoProgresso
{
    Paginas = 1,
    Percentual = 2,
    Minutos = 3,
    Episodios = 4,
}

/// <summary>
/// Definição de um acervo, em um único lugar: nomes, modos de progresso, papéis de crédito e métricas.
/// Seletor de acervo, filtros, metas e Clepsidra são derivados desta lista.
/// </summary>
public sealed record Acervo(
    TipoObra Tipo,
    string NomeTematico,
    string NomeFuncional,
    IReadOnlyList<ModoProgresso> ModosProgresso,
    IReadOnlyList<PapelCredito> PapeisCredito,
    bool ContaPaginas,
    bool ContaHoras)
{
    public static readonly Acervo RolosDePergaminho = new(
        TipoObra.Livro, "Rolos de Pergaminho", "Livros",
        [ModoProgresso.Paginas, ModoProgresso.Percentual, ModoProgresso.Minutos],
        [PapelCredito.Autor, PapelCredito.Tradutor, PapelCredito.Ilustrador],
        ContaPaginas: true, ContaHoras: false);

    public static readonly Acervo Anfiteatro = new(
        TipoObra.Filme, "Anfiteatro", "Filmes",
        [ModoProgresso.Minutos],
        [PapelCredito.Diretor, PapelCredito.Roteirista, PapelCredito.Elenco],
        ContaPaginas: false, ContaHoras: true);

    public static readonly Acervo Cronicas = new(
        TipoObra.Serie, "Crônicas", "Séries",
        [ModoProgresso.Episodios],
        [PapelCredito.Criador, PapelCredito.Roteirista, PapelCredito.Elenco],
        ContaPaginas: false, ContaHoras: true);

    public static IReadOnlyList<Acervo> Todos { get; } = [RolosDePergaminho, Anfiteatro, Cronicas];

    public static Acervo De(TipoObra tipo) =>
        Todos.FirstOrDefault(a => a.Tipo == tipo)
        ?? throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "Acervo não definido para o tipo.");
}
