using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;

namespace Clio.Infrastructure.Imagens;

public sealed class ArmazenamentoS3 : IArmazenamento, IDisposable
{
    private readonly AmazonS3Client _s3;
    private readonly string _bucket;
    private readonly Protocol _protocolo;

    public ArmazenamentoS3(IOptions<OpcoesArmazenamento> opcoes)
    {
        var o = opcoes.Value;
        _bucket = o.Bucket;
        _protocolo = o.Endpoint.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ? Protocol.HTTP : Protocol.HTTPS;
        _s3 = new AmazonS3Client(
            new BasicAWSCredentials(o.ChaveAcesso, o.ChaveSecreta),
            new AmazonS3Config
            {
                ServiceURL = o.Endpoint,
                AuthenticationRegion = o.Regiao,
                ForcePathStyle = true,
                // Somas de verificação só quando a operação exige: R2 e SeaweedFS não aceitam todas.
                RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
            });
    }

    public async Task<Uri> GerarUrlEnvioAsync(string chave, string tipo, DateTimeOffset expiraEm, CancellationToken ct)
    {
        var url = await _s3.GetPreSignedURLAsync(new GetPreSignedUrlRequest
        {
            BucketName = _bucket,
            Key = chave,
            Verb = HttpVerb.PUT,
            ContentType = tipo,
            Expires = expiraEm.UtcDateTime,
            Protocol = _protocolo,
        });
        return new Uri(url);
    }

    public async Task<ObjetoArmazenado?> LerAsync(string chave, long tamanhoMaximo, CancellationToken ct)
    {
        try
        {
            var meta = await _s3.GetObjectMetadataAsync(_bucket, chave, ct);
            var tamanho = meta.ContentLength;
            if (tamanho > tamanhoMaximo)
            {
                return new ObjetoArmazenado(tamanho, null);
            }

            using var resposta = await _s3.GetObjectAsync(_bucket, chave, ct);
            using var memoria = new MemoryStream((int)tamanho);
            await resposta.ResponseStream.CopyToAsync(memoria, ct);
            return new ObjetoArmazenado(memoria.Length, memoria.ToArray());
        }
        catch (AmazonS3Exception e) when (e.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task GravarAsync(string chave, byte[] dados, string tipo, CancellationToken ct)
    {
        using var conteudo = new MemoryStream(dados, writable: false);
        var pedido = new PutObjectRequest
        {
            BucketName = _bucket,
            Key = chave,
            InputStream = conteudo,
            ContentType = tipo,
        };
        // Cada versão tem chave própria: o conteúdo de uma chave nunca muda.
        pedido.Headers.CacheControl = "public, max-age=31536000, immutable";
        await _s3.PutObjectAsync(pedido, ct);
    }

    public Task ApagarAsync(string chave, CancellationToken ct) => _s3.DeleteObjectAsync(_bucket, chave, ct);

    public async Task ApagarPrefixoAsync(string prefixo, CancellationToken ct)
    {
        string? continuacao = null;
        do
        {
            var pagina = await _s3.ListObjectsV2Async(new ListObjectsV2Request
            {
                BucketName = _bucket,
                Prefix = prefixo,
                ContinuationToken = continuacao,
            }, ct);

            foreach (var objeto in pagina.S3Objects ?? [])
            {
                await _s3.DeleteObjectAsync(_bucket, objeto.Key, ct);
            }

            continuacao = pagina.IsTruncated == true ? pagina.NextContinuationToken : null;
        }
        while (continuacao is not null);
    }

    public void Dispose() => _s3.Dispose();
}
