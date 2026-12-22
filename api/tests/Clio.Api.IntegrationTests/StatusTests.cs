using System.Net;
using System.Net.Http.Json;
using Clio.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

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

    [Theory]
    [InlineData("/health/vivo")]
    [InlineData("/health/pronto")]
    public async Task Health_separa_processo_vivo_de_pronto_para_trafego(string caminho)
    {
        var resposta = await factory.CreateClient().GetAsync(new Uri(caminho, UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("Healthy", await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Chaves_do_data_protection_ficam_no_banco()
    {
        // Um token protegido por uma instância vale em outra (outro deploy, outra réplica).
        var protegido = factory.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("teste").Protect("link");

        await using var escopo = factory.Services.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<ClioDbContext>();
        Assert.True(await db.DataProtectionKeys.AnyAsync(TestContext.Current.CancellationToken));
        Assert.NotEmpty(protegido);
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
