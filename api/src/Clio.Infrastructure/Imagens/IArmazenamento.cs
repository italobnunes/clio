namespace Clio.Infrastructure.Imagens;

/// <summary>Um objeto lido do armazenamento. <see cref="Dados"/> é nulo quando passou do tamanho máximo.</summary>
public sealed record ObjetoArmazenado(long Tamanho, byte[]? Dados);

/// <summary>Armazenamento de arquivos (S3). A leitura pública é por URL, fora da API.</summary>
public interface IArmazenamento
{
    /// <summary>URL assinada para o cliente enviar o arquivo direto, com PUT e o Content-Type informado.</summary>
    Task<Uri> GerarUrlEnvioAsync(string chave, string tipo, DateTimeOffset expiraEm, CancellationToken ct);

    /// <summary>Lê o objeto; nulo se não existe.</summary>
    Task<ObjetoArmazenado?> LerAsync(string chave, long tamanhoMaximo, CancellationToken ct);

    Task GravarAsync(string chave, byte[] dados, string tipo, CancellationToken ct);

    Task ApagarAsync(string chave, CancellationToken ct);

    /// <summary>Apaga tudo o que começa com o prefixo.</summary>
    Task ApagarPrefixoAsync(string prefixo, CancellationToken ct);
}
