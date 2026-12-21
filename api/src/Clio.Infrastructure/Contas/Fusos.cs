namespace Clio.Infrastructure.Contas;

/// <summary>Fusos horários aceitos no perfil: só identificadores IANA (os mesmos do navegador).</summary>
public static class Fusos
{
    public static bool Valido(string? fuso)
    {
        if (string.IsNullOrWhiteSpace(fuso) || fuso.Length > 64)
        {
            return false;
        }

        // "UTC" é IANA; os demais precisam ser IANA (não ids do Windows, como "E. South America Standard Time").
        return TimeZoneInfo.TryFindSystemTimeZoneById(fuso, out _)
            && (fuso == "UTC" || TimeZoneInfo.TryConvertIanaIdToWindowsId(fuso, out _));
    }
}
