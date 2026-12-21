namespace Clio.Infrastructure.Contas;

/// <summary>
/// Um pedido de exportação de dados (LGPD, docs/04 §8). O ZIP fica no banco, e não no
/// armazenamento de imagens (que é de leitura pública), e expira depois de alguns dias.
/// </summary>
public sealed class Exportacao
{
    public const int DiasDisponivel = 7;

    private Exportacao() { } // EF Core

    public Guid Id { get; private set; }
    public Guid UsuarioId { get; private set; }
    public DateTimeOffset PedidaEm { get; private set; }
    public DateTimeOffset? ProntaEm { get; private set; }
    public DateTimeOffset? ExpiraEm { get; private set; }
    public byte[]? Arquivo { get; private set; }
    public int? Tamanho { get; private set; }

    public bool Pronta => ProntaEm is not null;

    public static Exportacao Nova(Guid usuarioId, DateTimeOffset agora) =>
        new() { Id = Guid.CreateVersion7(), UsuarioId = usuarioId, PedidaEm = agora };

    /// <summary>Os dados do pedido, sem o arquivo (para listar sem carregar o ZIP).</summary>
    public static Exportacao Resumo(Guid id, Guid usuarioId, DateTimeOffset pedidaEm, DateTimeOffset? prontaEm, DateTimeOffset? expiraEm, int? tamanho) =>
        new() { Id = id, UsuarioId = usuarioId, PedidaEm = pedidaEm, ProntaEm = prontaEm, ExpiraEm = expiraEm, Tamanho = tamanho };

    public void Concluir(byte[] arquivo, DateTimeOffset agora)
    {
        Arquivo = arquivo;
        Tamanho = arquivo.Length;
        ProntaEm = agora;
        ExpiraEm = agora.AddDays(DiasDisponivel);
    }
}
