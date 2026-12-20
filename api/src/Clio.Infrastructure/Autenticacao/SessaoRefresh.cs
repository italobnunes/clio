namespace Clio.Infrastructure.Autenticacao;

/// <summary>
/// Um refresh token emitido. Só o hash (SHA-256) é guardado. Tokens são rotativos:
/// cada uso gera um novo na mesma família; reapresentar um token já usado (fora da
/// janela de tolerância) revoga a família inteira, indicando possível roubo.
/// </summary>
public sealed class SessaoRefresh
{
    public Guid Id { get; set; }
    public Guid UsuarioId { get; set; }
    public Guid FamiliaId { get; set; }
    public required string TokenHash { get; set; }
    public DateTimeOffset CriadaEm { get; set; }
    public DateTimeOffset ExpiraEm { get; set; }
    public DateTimeOffset? UsadaEm { get; set; }
    public DateTimeOffset? RevogadaEm { get; set; }
    public string? UserAgent { get; set; }
}
