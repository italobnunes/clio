using Clio.Domain.Imagens;
using Microsoft.Extensions.Options;

namespace Clio.Infrastructure.Imagens;

/// <summary>Uma variante pronta de uma imagem.</summary>
public sealed record VarianteImagem(int Largura, int Altura, string Url);

/// <summary>Imagem pública com suas variantes, da menor para a maior.</summary>
public sealed record ImagemPublica(IReadOnlyList<VarianteImagem> Variantes);

/// <summary>Onde ficam as imagens no bucket e como chegar a elas pela URL pública.</summary>
public sealed class UrlsImagem(IOptions<OpcoesArmazenamento> opcoes)
{
    private readonly string _base = opcoes.Value.UrlPublica.TrimEnd('/');

    public static string PrefixoCapa(Guid obraId) => $"capas/{obraId}/";

    public static string PrefixoAvatar(Guid usuarioId) => $"avatares/{usuarioId}/";

    public static string ChaveEnvio(Guid usuarioId, Guid envioId) => $"envios/{usuarioId}/{envioId}";

    public static string ChaveVariante(string prefixo, Guid versao, int largura) => $"{prefixo}{versao}/{largura}.webp";

    /// <summary>A capa enviada vale mais; sem ela, a do catálogo de origem.</summary>
    public ImagemPublica? Capa(Guid obraId, Guid? versao, string? origem = null) =>
        Imagem(PrefixoCapa(obraId), versao, FinalidadeImagem.Capa) ?? CapasExternas.Imagem(origem);

    public ImagemPublica? Avatar(Guid usuarioId, Guid? versao) => Imagem(PrefixoAvatar(usuarioId), versao, FinalidadeImagem.Avatar);

    private ImagemPublica? Imagem(string prefixo, Guid? versao, FinalidadeImagem finalidade) =>
        versao is not { } v
            ? null
            : new ImagemPublica([.. RegrasImagem.Larguras(finalidade).Select(l =>
                new VarianteImagem(l, RegrasImagem.Altura(finalidade, l), $"{_base}/{ChaveVariante(prefixo, v, l)}"))]);
}
