namespace Clio.Domain.Contas;

/// <summary>Tema da interface. Escuro é o padrão e a expressão principal da marca (docs/02).</summary>
public enum Tema
{
    Escuro = 1,
    Claro = 2,

    /// <summary>Segue o modo do sistema operacional.</summary>
    Sistema = 3,
}

/// <summary>Como os spoilers aparecem (docs/04 §3): uma configuração única, com três valores.</summary>
public enum ModoSpoiler
{
    /// <summary>Revela automaticamente em obras que a pessoa concluiu (padrão).</summary>
    AutoConcluidas = 1,
    SempreOcultar = 2,
    NuncaOcultar = 3,
}

/// <summary>
/// Preferências de uso de uma conta. Criadas sob demanda: quem nunca mudou nada não tem linha
/// e recebe os padrões. Os demais campos de docs/07 (notificações, idioma…) entram com as
/// entregas que os usam.
/// </summary>
public sealed class Preferencias
{
    private Preferencias() { } // EF Core

    public Guid UsuarioId { get; private set; }
    public Tema Tema { get; private set; } = Tema.Escuro;
    public ModoSpoiler ModoSpoiler { get; private set; } = ModoSpoiler.AutoConcluidas;
    public DateTimeOffset AtualizadoEm { get; private set; }

    public static Preferencias Padrao(Guid usuarioId) => new() { UsuarioId = usuarioId };

    public void DefinirTema(Tema tema, DateTimeOffset agora)
    {
        if (!Enum.IsDefined(tema))
        {
            throw new ArgumentOutOfRangeException(nameof(tema), tema, "Tema desconhecido.");
        }

        Tema = tema;
        AtualizadoEm = agora;
    }

    public void DefinirModoSpoiler(ModoSpoiler modo, DateTimeOffset agora)
    {
        if (!Enum.IsDefined(modo))
        {
            throw new ArgumentOutOfRangeException(nameof(modo), modo, "Modo de spoiler desconhecido.");
        }

        ModoSpoiler = modo;
        AtualizadoEm = agora;
    }
}
