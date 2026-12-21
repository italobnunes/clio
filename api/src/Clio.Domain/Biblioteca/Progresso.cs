using Clio.Domain.Acervos;
using Clio.Domain.Obras;

namespace Clio.Domain.Biblioteca;

/// <summary>
/// O que o registro precisa saber da obra para contar progresso: acervo, totais e se a série
/// ainda está saindo (base da marca "em dia", D4).
/// </summary>
public sealed record ObraProgresso(
    TipoObra Tipo,
    int? TotalPaginas,
    int? DuracaoMin,
    IReadOnlyList<(int Numero, int TotalEpisodios)> Temporadas,
    SituacaoPublicacao? Situacao)
{
    public const int ValorMaximo = 100_000;

    public static ObraProgresso De(Obra obra) => new(
        obra.Tipo,
        obra.TotalPaginas,
        obra.DuracaoMin,
        [.. obra.Temporadas.OrderBy(t => t.Numero).Select(t => (t.Numero, t.TotalEpisodios))],
        obra.SituacaoPublicacao);

    public int TotalEpisodios => Temporadas.Sum(t => t.TotalEpisodios);

    /// <summary>Série que ainda lança episódios: concluir nela significa ficar "em dia".</summary>
    public bool EmAndamento =>
        Tipo == TipoObra.Serie && Situacao is SituacaoPublicacao.EmAndamento or SituacaoPublicacao.Hiato;

    /// <summary>Modos do acervo (docs/04 §2); o primeiro é o padrão de um ciclo novo.</summary>
    public IReadOnlyList<ModoProgresso> ModosDisponiveis => Acervo.De(Tipo).ModosProgresso;

    public ModoProgresso ModoPadrao => ModosDisponiveis[0];

    /// <summary>Onde o progresso termina, se dá para saber (audiolivro em minutos não tem fim conhecido).</summary>
    public int? Total(ModoProgresso modo, int? totalPersonalizado) => modo switch
    {
        ModoProgresso.Paginas => totalPersonalizado ?? TotalPaginas,
        ModoProgresso.Percentual => 100,
        ModoProgresso.Minutos when Tipo == TipoObra.Filme => DuracaoMin,
        ModoProgresso.Episodios => TotalEpisodios,
        _ => null,
    };

    /// <summary>Episódio de número absoluto (1 = T1E1) como temporada e episódio. Nulo fora da série.</summary>
    public (int Temporada, int Episodio)? Posicao(int indice)
    {
        if (indice < 1)
        {
            return null;
        }

        var restante = indice;
        foreach (var (numero, total) in Temporadas)
        {
            if (restante <= total)
            {
                return (numero, restante);
            }

            restante -= total;
        }

        return null;
    }
}

/// <summary>Uma atualização de progresso (docs/04 §2), base do gráfico de ritmo e da Coroa da Constância.</summary>
public sealed class HistoricoProgresso
{
    private HistoricoProgresso() { } // EF Core

    public Guid Id { get; private set; }
    public Guid RegistroId { get; private set; }
    public Guid CicloId { get; private set; }
    public DateTimeOffset Em { get; private set; }
    public ModoProgresso Modo { get; private set; }

    /// <summary>Posição depois da atualização, na unidade do modo.</summary>
    public int Valor { get; private set; }

    /// <summary>
    /// Quanto andou, na unidade normalizada do acervo (páginas, minutos ou episódios). Nulo quando
    /// não dá para comparar (ex.: % sem total de páginas, ou troca de páginas para minutos).
    /// </summary>
    public int? Delta { get; private set; }

    internal static HistoricoProgresso Novo(Guid registroId, Guid cicloId, DateTimeOffset em, ModoProgresso modo, int valor, int? delta) => new()
    {
        Id = Guid.CreateVersion7(),
        RegistroId = registroId,
        CicloId = cicloId,
        Em = em,
        Modo = modo,
        Valor = valor,
        Delta = delta,
    };
}
