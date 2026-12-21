namespace Clio.Domain.Contas;

/// <summary>
/// Dados de perfil de uma conta. A conta de acesso (e-mail, senha, logins) fica no Identity;
/// o perfil guarda o que o produto usa. Ver docs/07-modelo-de-dados.md.
/// </summary>
public sealed class Perfil
{
    public const int NomeExibicaoMaximo = 60;
    public const string FusoPadrao = "America/Sao_Paulo";

    private Perfil() { } // EF Core

    public Guid UsuarioId { get; private set; }
    public string NomeExibicao { get; private set; } = "";
    public string FusoHorario { get; private set; } = FusoPadrao;

    /// <summary>Versão do avatar enviado (variantes em avatares/{usuário}/{versão}/); nula sem avatar.</summary>
    public Guid? AvatarVersao { get; private set; }

    /// <summary>Quando o usuário declarou ter 16 anos ou mais (D10).</summary>
    public DateTimeOffset DeclarouMaioridadeEm { get; private set; }

    public DateTimeOffset TermosAceitosEm { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; }

    /// <summary>Quando a pessoa terminou (ou pulou) o onboarding (docs/03 §2.10); nulo = ainda não passou por ele.</summary>
    public DateTimeOffset? OnboardingConcluidoEm { get; private set; }

    public static Perfil Criar(Guid usuarioId, string nomeExibicao, DateTimeOffset agora)
    {
        var nome = NormalizarNome(nomeExibicao);
        if (nome.Length == 0)
        {
            throw new ArgumentException("Nome de exibição é obrigatório.", nameof(nomeExibicao));
        }

        return new Perfil
        {
            UsuarioId = usuarioId,
            NomeExibicao = nome,
            DeclarouMaioridadeEm = agora,
            TermosAceitosEm = agora,
            CriadoEm = agora,
        };
    }

    /// <summary>Troca o avatar; devolve a versão anterior, para apagar as variantes antigas.</summary>
    public Guid? DefinirAvatar(Guid? versao)
    {
        var anterior = AvatarVersao;
        AvatarVersao = versao;
        return anterior;
    }

    /// <summary>Troca o nome de exibição (normalizado). Nome vazio é recusado.</summary>
    public void DefinirNome(string nomeExibicao)
    {
        var nome = NormalizarNome(nomeExibicao);
        if (nome.Length == 0)
        {
            throw new ArgumentException("Nome de exibição é obrigatório.", nameof(nomeExibicao));
        }

        NomeExibicao = nome;
    }

    /// <summary>Marca o onboarding como feito. Repetir não muda a data.</summary>
    public void ConcluirOnboarding(DateTimeOffset agora) => OnboardingConcluidoEm ??= agora;

    /// <summary>Fuso IANA (ex.: America/Sao_Paulo). Quem chama valida se o fuso existe.</summary>
    public void DefinirFuso(string fuso) => FusoHorario = fuso;

    /// <summary>Remove espaços extras e limita o tamanho.</summary>
    public static string NormalizarNome(string? nome)
    {
        var limpo = string.Join(' ', (nome ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        return limpo.Length > NomeExibicaoMaximo ? limpo[..NomeExibicaoMaximo].TrimEnd() : limpo;
    }
}
