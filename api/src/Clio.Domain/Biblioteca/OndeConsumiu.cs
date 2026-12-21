using Clio.Domain.Acervos;

namespace Clio.Domain.Biblioteca;

/// <summary>
/// "Onde consumiu" (docs/04 §1.4): tags livres por ciclo. As padrão vêm daqui, por acervo; as da
/// pessoa são as que ela já usou. Nomes iguais depois de normalizados (caixa, acento, pontuação)
/// são a mesma tag, e fica a grafia que já existia.
/// </summary>
public static class OndeConsumiu
{
    public const int MaximoPorCiclo = 5;
    public const int NomeMaximo = 30;

    private static readonly string[] Streaming =
        ["Netflix", "Prime Video", "Disney+", "Max", "Globoplay", "Apple TV+", "Paramount+", "TV aberta"];

    /// <summary>Tags padrão de cada acervo, na ordem em que aparecem como sugestão.</summary>
    public static IReadOnlyList<string> Padrao(TipoObra tipo) => tipo switch
    {
        TipoObra.Livro => ["Livro físico", "E-book", "Audiolivro", "Biblioteca", "Emprestado"],
        TipoObra.Filme => ["Cinema", .. Streaming, "Blu-ray ou DVD"],
        TipoObra.Serie => [.. Streaming, "Blu-ray ou DVD"],
        _ => [],
    };

    /// <summary>
    /// Limpa os nomes (espaços, vazios, repetidos) e devolve nulo se passar dos limites.
    /// A ordem de quem escolheu é mantida.
    /// </summary>
    public static List<string>? Normalizar(IEnumerable<string?> tags)
    {
        var limpas = new List<string>();
        var vistas = new HashSet<string>(StringComparer.Ordinal);
        foreach (var tag in tags)
        {
            var nome = string.Join(' ', (tag ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            var chave = Texto.Normalizar(nome);
            if (chave.Length == 0 || !vistas.Add(chave))
            {
                continue;
            }

            if (nome.Length > NomeMaximo)
            {
                return null;
            }

            limpas.Add(nome);
        }

        return limpas.Count > MaximoPorCiclo ? null : limpas;
    }

    /// <summary>Troca cada nome pela grafia de uma tag já conhecida com a mesma forma normalizada.</summary>
    public static List<string> Resolver(IEnumerable<string?> pedidas, IEnumerable<string> conhecidas)
    {
        var grafias = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var nome in conhecidas)
        {
            grafias.TryAdd(Texto.Normalizar(nome), nome);
        }

        return [.. pedidas.Select(p => p is null ? null : grafias.GetValueOrDefault(Texto.Normalizar(p), p)).OfType<string>()];
    }
}
