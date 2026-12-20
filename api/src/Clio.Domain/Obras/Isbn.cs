namespace Clio.Domain.Obras;

/// <summary>ISBN validado e guardado sempre como ISBN-13 (ISBN-10 é convertido).</summary>
public static class Isbn
{
    /// <summary>Aceita ISBN-10 ou ISBN-13, com ou sem hífens e espaços. Inválido → null.</summary>
    public static string? Normalizar(string? entrada)
    {
        if (string.IsNullOrWhiteSpace(entrada))
        {
            return null;
        }

        var limpo = new string([.. entrada.Where(c => c is not ('-' or ' '))]).ToUpperInvariant();

        if (limpo.Length == 13 && limpo.All(char.IsAsciiDigit))
        {
            return DigitoIsbn13(limpo[..12]) == limpo[12] - '0' ? limpo : null;
        }

        if (limpo.Length == 10 && limpo[..9].All(char.IsAsciiDigit) && (char.IsAsciiDigit(limpo[9]) || limpo[9] == 'X'))
        {
            var soma = 0;
            for (var i = 0; i < 9; i++)
            {
                soma += (limpo[i] - '0') * (10 - i);
            }

            soma += limpo[9] == 'X' ? 10 : limpo[9] - '0';
            if (soma % 11 != 0)
            {
                return null;
            }

            var base13 = "978" + limpo[..9];
            return base13 + DigitoIsbn13(base13);
        }

        return null;
    }

    private static int DigitoIsbn13(string doze)
    {
        var soma = 0;
        for (var i = 0; i < 12; i++)
        {
            soma += (doze[i] - '0') * (i % 2 == 0 ? 1 : 3);
        }

        return (10 - soma % 10) % 10;
    }
}
