using System.ComponentModel.DataAnnotations;

namespace Clio.Infrastructure.Autenticacao;

/// <summary>Seção "Autenticacao" da configuração. Ver docs/10-stack-e-arquitetura.md §3.3.</summary>
public sealed class OpcoesAutenticacao
{
    public const string Secao = "Autenticacao";

    [Required] public OpcoesJwt Jwt { get; set; } = new();

    /// <summary>Validade do refresh token (sessão "lembrada").</summary>
    [Range(1, 365)] public int DiasRenovacao { get; set; } = 30;

    /// <summary>
    /// Janela em que um refresh token já usado ainda é aceito sem revogar a família:
    /// cobre requisições paralelas do navegador que renovam ao mesmo tempo.
    /// </summary>
    [Range(0, 300)] public int SegundosToleranciaReuso { get; set; } = 30;

    [Range(5, 60)] public int MinutosLinkMagico { get; set; } = 15;

    /// <summary>URL do front, usada para montar links enviados por e-mail.</summary>
    [Required, Url] public string UrlWeb { get; set; } = "";

    /// <summary>Client IDs OAuth do Google aceitos como audiência. Vazio = login com Google desativado.</summary>
    public string[] GoogleClientIds { get; set; } = [];
}

public sealed class OpcoesJwt
{
    [Required] public string Emissor { get; set; } = "clio-api";
    [Required] public string Audiencia { get; set; } = "clio";

    /// <summary>Chave HMAC-SHA256 (mínimo 32 caracteres). Em produção vem de variável de ambiente/cofre.</summary>
    [Required, MinLength(32)] public string Chave { get; set; } = "";

    [Range(1, 60)] public int MinutosAcesso { get; set; } = 15;
}
