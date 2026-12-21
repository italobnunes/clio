using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Clio.Domain.Obras;
using Clio.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using static Clio.Api.IntegrationTests.Apoio;

namespace Clio.Api.IntegrationTests;

/// <summary>Capas e avatares: envio por URL assinada, conferência e variantes (docs/10 §3.6).</summary>
public sealed class ImagensTests(ClioApiFactory factory) : IClassFixture<ClioApiFactory>
{
    private ArmazenamentoFake Armazenamento => factory.Armazenamento;

    /// <summary>Faixas verticais: azul nas pontas, vermelho no terço do meio.</summary>
    private static byte[] Imagem(int largura, int altura, SKEncodedImageFormat formato = SKEncodedImageFormat.Png)
    {
        using var superficie = SKSurface.Create(new SKImageInfo(largura, altura));
        superficie.Canvas.Clear(SKColors.Blue);
        using var vermelho = new SKPaint { Color = SKColors.Red };
        superficie.Canvas.DrawRect(largura / 3f, 0, largura / 3f, altura, vermelho);
        using var imagem = superficie.Snapshot();
        using var dados = imagem.Encode(formato, 90);
        return dados.ToArray();
    }

    private static async Task<string> NovaObra(HttpClient client)
    {
        var obra = await (await client.PostAsJsonAsync(new Uri("/v1/obras", UriKind.Relative),
            new { tipo = "livro", titulo = $"Livro {Guid.NewGuid():N}", totalPaginas = 200, ignorarSemelhantes = true }, Ct))
            .LerJsonAsync(HttpStatusCode.Created);
        return obra.GetProperty("id").GetString()!;
    }

    /// <summary>Pede o envio e faz o PUT (no dublê), como o cliente faria. Devolve o id do envio.</summary>
    private async Task<string> Enviar(HttpClient client, byte[] dados, string tipo = "image/png")
    {
        var envio = await (await client.PostAsJsonAsync(new Uri("/v1/imagens/envios", UriKind.Relative),
            new { tipo, tamanho = dados.Length }, Ct)).LerJsonAsync();
        Assert.Equal("PUT", envio.GetProperty("metodo").GetString());
        Armazenamento.Colocar(envio.GetProperty("url").GetString()!, dados, tipo);
        return envio.GetProperty("id").GetString()!;
    }

    private static Task<HttpResponseMessage> DefinirCapa(HttpClient client, string obraId, string? envioId) =>
        client.PutAsJsonAsync(new Uri($"/v1/obras/{obraId}/capa", UriKind.Relative), new { envioId }, Ct);

    private static async Task<JsonElement> Obra(HttpClient client, string obraId) =>
        await (await client.GetAsync(new Uri($"/v1/obras/{obraId}", UriKind.Relative), Ct)).LerJsonAsync();

    private static string Chave(string url) => url[(ClioApiFactory.UrlImagens.Length + 1)..];

    [Fact]
    public async Task Capa_gera_variantes_2_por_3_e_aparece_na_obra_na_busca_e_na_biblioteca()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var obraId = await NovaObra(client);
        Assert.True((await Obra(client, obraId)).GetProperty("podeEditarCapa").GetBoolean());

        var envioId = await Enviar(client, Imagem(900, 300));
        var capa = await (await DefinirCapa(client, obraId, envioId)).LerJsonAsync();

        var variantes = capa.GetProperty("variantes").EnumerateArray().ToList();
        Assert.Equal([160, 320, 640], variantes.Select(v => v.GetProperty("largura").GetInt32()));
        Assert.Equal([240, 480, 960], variantes.Select(v => v.GetProperty("altura").GetInt32()));
        Assert.Equal(variantes[1].GetProperty("url").GetString(), capa.GetProperty("url").GetString());

        // Recorte central: das faixas azul-vermelho-azul, a capa 2:3 pega só o vermelho do meio.
        var url = variantes[0].GetProperty("url").GetString()!;
        Assert.StartsWith($"{ClioApiFactory.UrlImagens}/capas/{obraId}/", url, StringComparison.Ordinal);
        Assert.EndsWith(".webp", url, StringComparison.Ordinal);
        using var variante = SKBitmap.Decode(Armazenamento.Dados(Chave(url)));
        Assert.Equal((160, 240), (variante.Width, variante.Height));
        foreach (var (x, y) in new[] { (5, 5), (80, 120), (154, 234) })
        {
            var cor = variante.GetPixel(x, y);
            Assert.True(cor.Red > 200 && cor.Blue < 60, $"Pixel ({x},{y}) deveria ser vermelho: {cor}");
        }

        // O arquivo enviado não fica guardado: só as variantes.
        Assert.DoesNotContain(Armazenamento.Chaves, k => k.EndsWith(envioId, StringComparison.Ordinal));

        Assert.Equal(url, (await Obra(client, obraId)).GetProperty("capa").GetProperty("variantes")[0].GetProperty("url").GetString());

        var titulo = (await Obra(client, obraId)).GetProperty("titulo").GetString()!;
        var busca = await (await client.GetAsync(new Uri($"/v1/busca?q={Uri.EscapeDataString(titulo)}", UriKind.Relative), Ct)).LerJsonAsync();
        Assert.Equal(capa.GetProperty("url").GetString(), busca.GetProperty("obras")[0].GetProperty("capa").GetProperty("url").GetString());

        await (await client.PostAsJsonAsync(new Uri("/v1/registros", UriKind.Relative), new { obraId, status = "desejado" }, Ct))
            .LerJsonAsync(HttpStatusCode.Created);
        var biblioteca = await (await client.GetAsync(new Uri("/v1/biblioteca?status=desejado", UriKind.Relative), Ct)).LerJsonAsync();
        var item = biblioteca.GetProperty("itens").EnumerateArray().Single(i => i.GetProperty("obra").GetProperty("id").GetString() == obraId);
        Assert.Equal(capa.GetProperty("url").GetString(), item.GetProperty("obra").GetProperty("capa").GetProperty("url").GetString());
    }

    [Fact]
    public async Task Trocar_ou_tirar_a_capa_apaga_as_variantes_antigas()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var obraId = await NovaObra(client);

        var primeira = await (await DefinirCapa(client, obraId, await Enviar(client, Imagem(400, 600, SKEncodedImageFormat.Jpeg), "image/jpeg"))).LerJsonAsync();
        var chavesPrimeira = primeira.GetProperty("variantes").EnumerateArray().Select(v => Chave(v.GetProperty("url").GetString()!)).ToList();
        Assert.All(chavesPrimeira, c => Assert.NotNull(Armazenamento.Dados(c)));

        var segunda = await (await DefinirCapa(client, obraId, await Enviar(client, Imagem(400, 600, SKEncodedImageFormat.Webp), "image/webp"))).LerJsonAsync();
        Assert.NotEqual(primeira.GetProperty("url").GetString(), segunda.GetProperty("url").GetString());
        Assert.All(chavesPrimeira, c => Assert.Null(Armazenamento.Dados(c)));

        var removida = await client.DeleteAsync(new Uri($"/v1/obras/{obraId}/capa", UriKind.Relative), Ct);
        Assert.Equal(HttpStatusCode.NoContent, removida.StatusCode);
        Assert.Equal(JsonValueKind.Null, (await Obra(client, obraId)).GetProperty("capa").ValueKind);
        Assert.DoesNotContain(Armazenamento.Chaves, k => k.StartsWith($"capas/{obraId}/", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("image/gif", 1000, "tipo")]
    [InlineData(null, 1000, "tipo")]
    [InlineData("image/png", 0, "tamanho")]
    [InlineData("image/png", 5 * 1024 * 1024 + 1, "tamanho")]
    public async Task Pedido_de_envio_invalido_e_400(string? tipo, long tamanho, string campo)
    {
        var client = await factory.ClienteAutenticadoAsync();

        var problema = await (await client.PostAsJsonAsync(new Uri("/v1/imagens/envios", UriKind.Relative), new { tipo, tamanho }, Ct))
            .LerJsonAsync(HttpStatusCode.BadRequest);

        Assert.True(problema.GetProperty("errors").TryGetProperty(campo, out _));
    }

    [Fact]
    public async Task Arquivo_que_nao_e_imagem_e_recusado_e_apagado()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var obraId = await NovaObra(client);
        var envioId = await Enviar(client, "não sou uma imagem"u8.ToArray(), "image/jpeg");

        var problema = await (await DefinirCapa(client, obraId, envioId)).LerJsonAsync(HttpStatusCode.BadRequest);

        Assert.True(problema.GetProperty("errors").TryGetProperty("envioId", out _));
        Assert.DoesNotContain(Armazenamento.Chaves, k => k.EndsWith(envioId, StringComparison.Ordinal));
        Assert.Equal(JsonValueKind.Null, (await Obra(client, obraId)).GetProperty("capa").ValueKind);
    }

    [Fact]
    public async Task Imagem_pequena_demais_ou_arquivo_grande_demais_e_400()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var obraId = await NovaObra(client);

        await (await DefinirCapa(client, obraId, await Enviar(client, Imagem(40, 60)))).LerJsonAsync(HttpStatusCode.BadRequest);

        // O tamanho pedido não obriga o arquivo enviado: a API confere de novo.
        var envio = await (await client.PostAsJsonAsync(new Uri("/v1/imagens/envios", UriKind.Relative),
            new { tipo = "image/png", tamanho = 1000 }, Ct)).LerJsonAsync();
        Armazenamento.Colocar(envio.GetProperty("url").GetString()!, new byte[5 * 1024 * 1024 + 1], "image/png");
        await (await DefinirCapa(client, obraId, envio.GetProperty("id").GetString())).LerJsonAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Envio_inexistente_ou_de_outra_pessoa_e_400()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var outra = await factory.ClienteAutenticadoAsync("Aspásia de Mileto");
        var obraId = await NovaObra(client);

        await (await DefinirCapa(client, obraId, Guid.NewGuid().ToString())).LerJsonAsync(HttpStatusCode.BadRequest);
        await (await DefinirCapa(client, obraId, null)).LerJsonAsync(HttpStatusCode.BadRequest);

        var envioAlheio = await Enviar(outra, Imagem(400, 600));
        await (await DefinirCapa(client, obraId, envioAlheio)).LerJsonAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Obra_de_outra_pessoa_e_404_e_obra_validada_e_403()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var outra = await factory.ClienteAutenticadoAsync("Aspásia de Mileto");
        var obraId = await NovaObra(client);

        var alheia = await DefinirCapa(outra, obraId, await Enviar(outra, Imagem(400, 600)));
        Assert.Equal(HttpStatusCode.NotFound, alheia.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ClioDbContext>();
            await db.Obras.Where(o => o.Id == Guid.Parse(obraId))
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.StatusValidacao, StatusValidacao.Validada), Ct);
        }

        Assert.False((await Obra(client, obraId)).GetProperty("podeEditarCapa").GetBoolean());
        var bloqueada = await (await DefinirCapa(client, obraId, await Enviar(client, Imagem(400, 600)))).LerJsonAsync(HttpStatusCode.Forbidden);
        Assert.Equal("capa_bloqueada", bloqueada.GetProperty("codigo").GetString());
        var removida = await client.DeleteAsync(new Uri($"/v1/obras/{obraId}/capa", UriKind.Relative), Ct);
        Assert.Equal(HttpStatusCode.Forbidden, removida.StatusCode);
    }

    [Fact]
    public async Task Avatar_e_quadrado_aparece_em_eu_e_pode_ser_tirado()
    {
        var client = await factory.ClienteAutenticadoAsync();

        var avatar = await (await client.PutAsJsonAsync(new Uri("/v1/eu/avatar", UriKind.Relative),
            new { envioId = await Enviar(client, Imagem(600, 300)) }, Ct)).LerJsonAsync();
        Assert.Equal([64, 128, 256], avatar.GetProperty("variantes").EnumerateArray().Select(v => v.GetProperty("altura").GetInt32()));

        var eu = await (await client.GetAsync(new Uri("/v1/eu", UriKind.Relative), Ct)).LerJsonAsync();
        Assert.Equal(avatar.GetProperty("url").GetString(), eu.GetProperty("avatar").GetProperty("url").GetString());

        var removido = await client.DeleteAsync(new Uri("/v1/eu/avatar", UriKind.Relative), Ct);
        Assert.Equal(HttpStatusCode.NoContent, removido.StatusCode);
        eu = await (await client.GetAsync(new Uri("/v1/eu", UriKind.Relative), Ct)).LerJsonAsync();
        Assert.Equal(JsonValueKind.Null, eu.GetProperty("avatar").ValueKind);
        Assert.DoesNotContain(Armazenamento.Chaves, k => k.StartsWith(Chave(avatar.GetProperty("url").GetString()!)[..^"128.webp".Length], StringComparison.Ordinal));
    }
}
