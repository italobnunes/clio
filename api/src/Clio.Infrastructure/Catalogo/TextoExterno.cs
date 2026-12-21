using System.Text;

namespace Clio.Infrastructure.Catalogo;

/// <summary>
/// Limpa texto vindo de fontes externas. Registros de bibliotecas trazem marcadores de controle
/// (ex.: U+0098 e U+009C em volta de artigos, para ordenar "O Hobbit" por "Hobbit"), que viram
/// quadradinhos na tela. Quebras de linha ficam só onde se pede (sinopses).
/// </summary>
internal static class TextoExterno
{
    public static string? Limpar(string? texto, bool manterLinhas = false)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return null;
        }

        var sb = new StringBuilder(texto.Length);
        foreach (var c in texto)
        {
            if (c == '\n' && manterLinhas)
            {
                sb.Append('\n');
            }
            else if (char.IsWhiteSpace(c))
            {
                sb.Append(' ');
            }
            else if (!char.IsControl(c))
            {
                sb.Append(c);
            }
        }

        var linhas = sb.ToString().Split('\n').Select(l => string.Join(' ', l.Split(' ', StringSplitOptions.RemoveEmptyEntries)));
        var limpo = string.Join('\n', linhas).Trim();
        return limpo.Length == 0 ? null : limpo;
    }
}
