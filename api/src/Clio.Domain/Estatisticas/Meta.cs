using Clio.Domain.Acervos;

namespace Clio.Domain.Estatisticas;

/// <summary>
/// Meta anual de um acervo (D15, docs/04 §7): quantos ciclos concluir no ano civil, no fuso da
/// pessoa. Cada acervo tem a sua, opcional. Pode mudar durante o ano; vale a última versão.
/// </summary>
public sealed class Meta
{
    public const int AlvoMinimo = 1;
    public const int AlvoMaximo = 1000;

    private Meta() { } // EF Core

    public Guid UsuarioId { get; private set; }
    public int Ano { get; private set; }
    public TipoObra Acervo { get; private set; }
    public int Alvo { get; private set; }
    public DateTimeOffset AtualizadaEm { get; private set; }

    /// <summary>
    /// Só o ano corrente e o seguinte aceitam meta: anos passados ficam como estavam (o histórico
    /// guarda a última versão), e o seguinte permite planejar na virada do ano.
    /// </summary>
    public static string? ValidarAno(int ano, int anoAtual) =>
        ano == anoAtual || ano == anoAtual + 1 ? null : "A meta só pode ser definida para este ano ou o próximo.";

    public static string? ValidarAlvo(int alvo) =>
        alvo is >= AlvoMinimo and <= AlvoMaximo ? null : $"A meta vai de {AlvoMinimo} a {AlvoMaximo}.";

    public static Meta Nova(Guid usuarioId, int ano, TipoObra acervo, int alvo, DateTimeOffset agora)
    {
        var meta = new Meta { UsuarioId = usuarioId, Ano = ano, Acervo = acervo };
        meta.Definir(alvo, agora);
        return meta;
    }

    public void Definir(int alvo, DateTimeOffset agora)
    {
        if (ValidarAlvo(alvo) is { } erro)
        {
            throw new ArgumentOutOfRangeException(nameof(alvo), alvo, erro);
        }

        Alvo = alvo;
        AtualizadaEm = agora;
    }
}
