namespace Clio.Domain.Imagens;

/// <summary>Para que serve uma imagem enviada: define o recorte e os tamanhos gerados.</summary>
public enum FinalidadeImagem
{
    Capa = 1,
    Avatar = 2,
}

/// <summary>
/// Limites e variantes das imagens enviadas (docs/10 §3.6). O arquivo original não é guardado:
/// só as variantes, recortadas no centro na proporção da finalidade e em WebP.
/// </summary>
public static class RegrasImagem
{
    public const long TamanhoMaximo = 5 * 1024 * 1024;
    public const int LadoMinimo = 64;
    public const int LadoMaximo = 6000;

    /// <summary>Tipos aceitos no envio; o conteúdo é conferido de novo ao processar.</summary>
    public static readonly IReadOnlySet<string> TiposAceitos =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "image/jpeg", "image/png", "image/webp" };

    /// <summary>Larguras geradas, da menor para a maior: lista, grade e página (com tela densa).</summary>
    public static IReadOnlyList<int> Larguras(FinalidadeImagem finalidade) => finalidade switch
    {
        FinalidadeImagem.Capa => [160, 320, 640],
        _ => [64, 128, 256],
    };

    /// <summary>Altura sobre largura: capas 2:3, avatares quadrados.</summary>
    public static double Proporcao(FinalidadeImagem finalidade) => finalidade == FinalidadeImagem.Capa ? 1.5 : 1;

    public static int Altura(FinalidadeImagem finalidade, int largura) => (int)Math.Round(largura * Proporcao(finalidade));

    public static readonly string MensagemTamanho = $"A imagem pode ter até {TamanhoMaximo / 1024 / 1024} MB.";

    /// <summary>Por que um pedido de envio não vale; nulo se vale.</summary>
    public static string? ValidarPedido(string? tipo, long tamanho) =>
        tipo is null || !TiposAceitos.Contains(tipo) ? "Envie uma imagem JPEG, PNG ou WebP."
        : tamanho <= 0 ? "O arquivo está vazio."
        : tamanho > TamanhoMaximo ? MensagemTamanho
        : null;
}
