using Clio.Domain.Imagens;
using SkiaSharp;

namespace Clio.Infrastructure.Imagens;

public abstract record ResultadoProcessamento
{
    public sealed record Pronta(IReadOnlyList<(int Largura, byte[] Dados)> Variantes) : ResultadoProcessamento;

    public sealed record Invalida(string Motivo) : ResultadoProcessamento;
}

/// <summary>
/// Confere o conteúdo da imagem e gera as variantes (docs/10 §3.6): respeita a orientação EXIF,
/// recorta no centro na proporção da finalidade e grava em WebP, sem metadados.
/// </summary>
public static class ProcessadorImagem
{
    public const string TipoVariante = "image/webp";
    private const int QualidadeWebp = 82;

    private static readonly HashSet<SKEncodedImageFormat> FormatosAceitos =
        [SKEncodedImageFormat.Jpeg, SKEncodedImageFormat.Png, SKEncodedImageFormat.Webp];

    public static ResultadoProcessamento Processar(byte[] dados, FinalidadeImagem finalidade)
    {
        using var codec = SKCodec.Create(new SKMemoryStream(dados));
        if (codec is null || !FormatosAceitos.Contains(codec.EncodedFormat))
        {
            return new ResultadoProcessamento.Invalida("O arquivo não é uma imagem JPEG, PNG ou WebP válida.");
        }

        var (largura, altura) = (codec.Info.Width, codec.Info.Height);
        if (Math.Min(largura, altura) < RegrasImagem.LadoMinimo || Math.Max(largura, altura) > RegrasImagem.LadoMaximo)
        {
            return new ResultadoProcessamento.Invalida(
                $"A imagem precisa ter entre {RegrasImagem.LadoMinimo} e {RegrasImagem.LadoMaximo} pixels de lado.");
        }

        using var original = Decodificar(codec, RegrasImagem.Larguras(finalidade)[^1]);
        if (original is null)
        {
            return new ResultadoProcessamento.Invalida("Não foi possível ler a imagem.");
        }

        using var orientada = Orientar(original, codec.EncodedOrigin);
        var recorte = Recorte(orientada.Width, orientada.Height, RegrasImagem.Proporcao(finalidade));

        var variantes = new List<(int, byte[])>();
        foreach (var l in RegrasImagem.Larguras(finalidade))
        {
            var info = new SKImageInfo(l, RegrasImagem.Altura(finalidade, l), SKColorType.Rgba8888, SKAlphaType.Premul);
            using var superficie = SKSurface.Create(info);
            superficie.Canvas.Clear(SKColors.White); // PNG com transparência: fundo claro, como papel
            superficie.Canvas.DrawImage(orientada, recorte, new SKRect(0, 0, info.Width, info.Height),
                new SKSamplingOptions(SKCubicResampler.Mitchell));
            using var imagem = superficie.Snapshot();
            using var codificada = imagem.Encode(SKEncodedImageFormat.Webp, QualidadeWebp);
            variantes.Add((l, codificada.ToArray()));
        }

        return new ResultadoProcessamento.Pronta(variantes);
    }

    /// <summary>
    /// Decodifica já reduzida quando o formato permite (JPEG em 1/2, 1/4, 1/8), sem descer abaixo
    /// do dobro da maior variante: uma foto de 6000 px não precisa ocupar 144 MB de memória.
    /// </summary>
    private static SKBitmap? Decodificar(SKCodec codec, int maiorLargura)
    {
        var menorLado = Math.Min(codec.Info.Width, codec.Info.Height);
        var escala = Math.Min(1f, maiorLargura * 2f / menorLado);
        var dimensoes = codec.GetScaledDimensions(escala);
        var info = new SKImageInfo(dimensoes.Width, dimensoes.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        var bitmap = new SKBitmap(info);
        var resultado = codec.GetPixels(info, bitmap.GetPixels());
        if (resultado is SKCodecResult.Success or SKCodecResult.IncompleteInput)
        {
            return bitmap;
        }

        bitmap.Dispose();
        return null;
    }

    /// <summary>Aplica a orientação gravada pela câmera (EXIF), para a foto não aparecer deitada.</summary>
    private static SKImage Orientar(SKBitmap bitmap, SKEncodedOrigin origem)
    {
        var (w, h) = (bitmap.Width, bitmap.Height);
        var trocaLados = origem is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        // x' = scaleX·x + skewX·y + transX ; y' = skewY·x + scaleY·y + transY
        var matriz = origem switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
            _ => SKMatrix.Identity,
        };

        var info = new SKImageInfo(trocaLados ? h : w, trocaLados ? w : h, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var superficie = SKSurface.Create(info);
        superficie.Canvas.SetMatrix(matriz);
        using var imagem = SKImage.FromBitmap(bitmap);
        superficie.Canvas.DrawImage(imagem, 0, 0, SKSamplingOptions.Default);
        return superficie.Snapshot();
    }

    /// <summary>Maior retângulo central com a proporção pedida (altura sobre largura).</summary>
    private static SKRect Recorte(int largura, int altura, double proporcao)
    {
        if (altura >= largura * proporcao)
        {
            var h = (float)(largura * proporcao);
            var topo = (altura - h) / 2;
            return new SKRect(0, topo, largura, topo + h);
        }

        var w = (float)(altura / proporcao);
        var esquerda = (largura - w) / 2;
        return new SKRect(esquerda, 0, esquerda + w, altura);
    }
}
