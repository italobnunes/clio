using System.Text.Json;

namespace Clio.Api.Endpoints;

/// <summary>
/// Lê um enum a partir do código em snake_case ("em_andamento"), o mesmo formato do JSON.
/// O binding de query string do minimal API não usa o conversor JSON, por isso este atalho.
/// </summary>
internal static class CodigoEnum
{
    public static bool TentarLer<T>(string codigo, out T valor)
        where T : struct, Enum
    {
        foreach (var candidato in Enum.GetValues<T>())
        {
            if (JsonNamingPolicy.SnakeCaseLower.ConvertName(candidato.ToString()) == codigo)
            {
                valor = candidato;
                return true;
            }
        }

        valor = default;
        return false;
    }

    public static string Escrever<T>(T valor)
        where T : struct, Enum =>
        JsonNamingPolicy.SnakeCaseLower.ConvertName(valor.ToString());
}
