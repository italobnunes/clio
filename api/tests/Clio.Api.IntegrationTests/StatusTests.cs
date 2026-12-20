using System.Net;
using System.Net.Http.Json;

namespace Clio.Api.IntegrationTests;

public sealed class StatusTests(ClioApiFactory factory) : IClassFixture<ClioApiFactory>
{
    [Fact]
    public async Task Health_responde_ok_com_banco_conectado()
    {
        var client = factory.CreateClient();

        var resposta = await client.GetAsync(new Uri("/health", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    [Fact]
    public async Task Status_lista_os_acervos_do_lancamento()
    {
        var client = factory.CreateClient();

        var status = await client.GetFromJsonAsync<StatusDto>(
            new Uri("/v1/status", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.NotNull(status);
        Assert.Equal("Clio", status.Nome);
        Assert.Equal(["livro", "filme", "serie"], status.Acervos.Select(a => a.Tipo));
    }

    private sealed record StatusDto(string Nome, string Versao, List<AcervoDto> Acervos);

    private sealed record AcervoDto(string Tipo, string NomeTematico, string NomeFuncional);
}
