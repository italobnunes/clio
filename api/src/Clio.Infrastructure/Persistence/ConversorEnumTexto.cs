using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Clio.Infrastructure.Persistence;

/// <summary>
/// Guarda enums como texto em snake_case ("em_andamento", "livro"), o mesmo código usado
/// pela API e pelos docs. Legível no banco e estável se a ordem do enum mudar.
/// </summary>
internal sealed class ConversorEnumTexto<T>() : ValueConverter<T, string>(
    valor => ParaTexto(valor),
    texto => DeTexto(texto))
    where T : struct, Enum
{
    private static readonly Dictionary<string, T> PorTexto =
        Enum.GetValues<T>().ToDictionary(v => JsonNamingPolicy.SnakeCaseLower.ConvertName(v.ToString()), v => v);

    public static string ParaTexto(T valor) => JsonNamingPolicy.SnakeCaseLower.ConvertName(valor.ToString());

    public static T DeTexto(string texto) =>
        PorTexto.TryGetValue(texto, out var valor)
            ? valor
            : throw new InvalidOperationException($"Valor '{texto}' desconhecido para {typeof(T).Name}.");
}
