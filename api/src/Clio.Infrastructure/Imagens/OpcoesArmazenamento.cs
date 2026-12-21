using System.ComponentModel.DataAnnotations;

namespace Clio.Infrastructure.Imagens;

/// <summary>
/// Armazenamento compatível com S3: Cloudflare R2 em produção, SeaweedFS no compose em dev (docs/10 §3.6).
/// </summary>
public sealed class OpcoesArmazenamento
{
    public const string Secao = "Armazenamento";

    /// <summary>Endereço da API S3 (ex.: http://localhost:8334 ou https://{conta}.r2.cloudflarestorage.com).</summary>
    [Required, Url]
    public string Endpoint { get; set; } = "";

    /// <summary>Região da assinatura: "auto" no R2, "us-east-1" nos demais.</summary>
    [Required]
    public string Regiao { get; set; } = "us-east-1";

    [Required]
    public string Bucket { get; set; } = "";

    [Required]
    public string ChaveAcesso { get; set; } = "";

    [Required]
    public string ChaveSecreta { get; set; } = "";

    /// <summary>Endereço público de leitura do bucket, sem barra no fim (domínio público do R2 em produção).</summary>
    [Required, Url]
    public string UrlPublica { get; set; } = "";

    /// <summary>Validade da URL assinada de envio.</summary>
    [Range(1, 60)]
    public int MinutosEnvio { get; set; } = 10;
}
