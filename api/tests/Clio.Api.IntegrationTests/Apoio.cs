using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Clio.Api.IntegrationTests;

/// <summary>Atalhos para testes que precisam de uma conta autenticada.</summary>
internal static class Apoio
{
    public const string SenhaPadrao = "pergaminho-secreto";

    public static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Cadastra, confirma o e-mail e devolve um cliente com o token de acesso.</summary>
    public static async Task<HttpClient> ClienteAutenticadoAsync(this ClioApiFactory factory, string nome = "Safo de Lesbos")
    {
        var client = factory.CreateClient();
        var email = $"conta-{Guid.NewGuid():N}@teste.clio";

        var cadastro = await client.PostAsJsonAsync(new Uri("/v1/auth/cadastro", UriKind.Relative), new
        {
            email,
            senha = SenhaPadrao,
            nomeExibicao = nome,
            declaraMaiorDe16 = true,
            aceitaTermos = true,
        }, Ct);
        Assert.Equal(HttpStatusCode.Accepted, cadastro.StatusCode);

        var (_, usuarioId, token) = factory.Emails.LinkDoUltimo(email);
        var confirmacao = await client.PostAsJsonAsync(new Uri("/v1/auth/confirmar-email", UriKind.Relative), new { usuarioId, token }, Ct);
        Assert.Equal(HttpStatusCode.OK, confirmacao.StatusCode);

        var tokens = await confirmacao.Content.ReadFromJsonAsync<JsonElement>(Ct);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", tokens.GetProperty("tokenAcesso").GetString());
        return client;
    }

    public static async Task<JsonElement> LerJsonAsync(this HttpResponseMessage resposta, HttpStatusCode esperado = HttpStatusCode.OK)
    {
        Assert.Equal(esperado, resposta.StatusCode);
        return await resposta.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }
}
