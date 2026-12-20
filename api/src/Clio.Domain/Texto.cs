using System.Globalization;
using System.Text;

namespace Clio.Domain;

public static class Texto
{
    /// <summary>
    /// Forma comparável de um texto: minúsculas, sem acentos e sem pontuação, com espaços
    /// únicos. "O Senhor dos Anéis: A Sociedade" → "o senhor dos aneis a sociedade".
    /// Usada para achar duplicatas e pessoas com o mesmo nome.
    /// </summary>
    public static string Normalizar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return "";
        }

        var decomposto = texto.Normalize(NormalizationForm.FormD);
        var resultado = new StringBuilder(decomposto.Length);
        var espacoPendente = false;

        foreach (var c in decomposto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(c))
            {
                if (espacoPendente && resultado.Length > 0)
                {
                    resultado.Append(' ');
                }

                espacoPendente = false;
                resultado.Append(char.ToLowerInvariant(c));
            }
            else
            {
                espacoPendente = true;
            }
        }

        return resultado.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Remove espaços nas pontas e colapsa espaços internos. Vazio vira null.</summary>
    public static string? Limpar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return null;
        }

        return string.Join(' ', texto.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
