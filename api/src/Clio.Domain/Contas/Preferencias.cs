namespace Clio.Domain.Contas;

/// <summary>Tema da interface. Escuro é o padrão e a expressão principal da marca (docs/02).</summary>
public enum Tema
{
    Escuro = 1,
    Claro = 2,

    /// <summary>Segue o modo do sistema operacional.</summary>
    Sistema = 3,
}

/// <summary>
/// Preferências de uso de uma conta. Criadas sob demanda: quem nunca mudou nada não tem linha
/// e recebe os padrões. Os demais campos de docs/07 (spoiler, notificações…) entram com as
/// entregas que os usam.
/// </summary>
public sealed class Preferencias
{
    private Preferencias() { } // EF Core

    public Guid UsuarioId { get; private set; }
    public Tema Tema { get; private set; } = Tema.Escuro;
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
}
