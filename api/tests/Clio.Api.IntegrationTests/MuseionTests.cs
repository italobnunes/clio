using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Clio.Domain.Acervos;
using Clio.Domain.Obras;
using Clio.Infrastructure.Catalogo;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using static Clio.Api.IntegrationTests.Apoio;

namespace Clio.Api.IntegrationTests;

/// <summary>Museion (trilho Lançamentos) e onboarding (docs/03 §2.3 e §2.10, entrega 1.13).</summary>
public sealed class MuseionTests(ClioApiFactory factory) : IClassFixture<ClioApiFactory>
{
    private static Uri U(string caminho) => new(caminho, UriKind.Relative);

    private sealed class CatalogoFalso : ICatalogoExterno
    {
        public Dictionary<TipoObra, List<ObraExterna>> Lancamentos { get; } = new() { [TipoObra.Filme] = [], [TipoObra.Serie] = [] };

        public bool Falhar { get; set; }

        public FonteExterna Fonte => FonteExterna.Tmdb;

        public IReadOnlySet<TipoObra> Tipos { get; } = new HashSet<TipoObra> { TipoObra.Filme, TipoObra.Serie };

        public Task<IReadOnlyList<ObraExterna>> BuscarAsync(string termo, TipoObra? tipo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ObraExterna>>([]);

        public Task<DetalheExterno?> ObterAsync(string idExterno, CancellationToken ct) =>
            Task.FromResult(Lancamentos.Values.SelectMany(l => l).FirstOrDefault(o => o.IdExterno == idExterno) is { } o
                ? new DetalheExterno(new NovaObra(o.Tipo, o.Titulo, null, o.Ano, null, DuracaoMin: 100), o.Capa)
                : null);

        public Task<IReadOnlyList<ObraExterna>> LancamentosAsync(TipoObra tipo, CancellationToken ct) =>
            Falhar ? throw new HttpRequestException("fora do ar") : Task.FromResult<IReadOnlyList<ObraExterna>>(Lancamentos.GetValueOrDefault(tipo) ?? []);
    }

    private readonly CatalogoFalso _catalogo = new();

    private async Task<HttpClient> Cliente()
    {
        var autenticado = await factory.ClienteAutenticadoAsync();
        var client = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<ICatalogoExterno>(_catalogo))).CreateClient();
        client.DefaultRequestHeaders.Authorization = autenticado.DefaultRequestHeaders.Authorization;
        return client;
    }

    private ObraExterna Lancamento(TipoObra tipo, string titulo)
    {
        var prefixo = tipo == TipoObra.Filme ? "filme" : "serie";
        var obra = new ObraExterna(FonteExterna.Tmdb, $"{prefixo}/{Random.Shared.Next(1, int.MaxValue)}", tipo, titulo, null, 2026, null,
            "https://image.tmdb.org/t/p/w342/p.jpg");
        _catalogo.Lancamentos[tipo].Add(obra);
        return obra;
    }

    private static string[] Titulos(JsonElement resposta) =>
        [.. resposta.GetProperty("itens").EnumerateArray().Select(i => i.GetProperty("obra").GetProperty("titulo").GetString()!)];

    [Fact]
    public async Task Lancamentos_IntercalaOsAcervos_EMostraOQueJaEstaNoClioENaBiblioteca()
    {
        var client = await Cliente();
        var filme1 = Lancamento(TipoObra.Filme, "Filme 1");
        Lancamento(TipoObra.Filme, "Filme 2");
        Lancamento(TipoObra.Serie, "Série 1");

        // O primeiro filme já foi trazido ao catálogo e está na biblioteca como desejado.
        var obra = await (await client.PostAsJsonAsync(U("/v1/obras/importar"), new { fonte = "tmdb", idExterno = filme1.IdExterno }, Ct))
            .LerJsonAsync(HttpStatusCode.Created);
        var obraId = obra.GetProperty("id").GetString();
        await (await client.PostAsJsonAsync(U("/v1/registros"), new { obraId, status = "desejado" }, Ct)).LerJsonAsync(HttpStatusCode.Created);

        var todos = await (await client.GetAsync(U("/v1/museion/lancamentos"), Ct)).LerJsonAsync();
        Assert.Equal("ok", todos.GetProperty("situacao").GetString());
        Assert.Equal(["filme", "serie"], todos.GetProperty("acervos").EnumerateArray().Select(a => a.GetString()));
        Assert.Equal(["Filme 1", "Série 1", "Filme 2"], Titulos(todos));

        var itens = todos.GetProperty("itens").EnumerateArray().ToList();
        Assert.Equal(obraId, itens[0].GetProperty("obraId").GetString());
        Assert.Equal("desejado", itens[0].GetProperty("biblioteca").GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, itens[1].GetProperty("obraId").ValueKind);
        Assert.Equal(JsonValueKind.Null, itens[1].GetProperty("biblioteca").ValueKind);

        // Outra pessoa vê a obra no catálogo, mas sem status (a biblioteca é de cada um).
        var outra = await Cliente();
        var vistoPorOutra = (await (await outra.GetAsync(U("/v1/museion/lancamentos?acervo=filme"), Ct)).LerJsonAsync())
            .GetProperty("itens").EnumerateArray().First();
        Assert.Equal(obraId, vistoPorOutra.GetProperty("obraId").GetString());
        Assert.Equal(JsonValueKind.Null, vistoPorOutra.GetProperty("biblioteca").ValueKind);

        Assert.Equal(["Série 1"], Titulos(await (await client.GetAsync(U("/v1/museion/lancamentos?acervo=serie"), Ct)).LerJsonAsync()));
        Assert.Empty(Titulos(await (await client.GetAsync(U("/v1/museion/lancamentos?acervo=livro"), Ct)).LerJsonAsync()));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(U("/v1/museion/lancamentos?acervo=hq"), Ct)).StatusCode);
    }

    [Fact]
    public async Task Lancamentos_FonteForaDoAr_DevolveVazioSemQuebrar()
    {
        var client = await Cliente();
        Lancamento(TipoObra.Filme, "Não aparece");
        _catalogo.Falhar = true;

        var resposta = await (await client.GetAsync(U("/v1/museion/lancamentos"), Ct)).LerJsonAsync();

        Assert.Equal("indisponivel", resposta.GetProperty("situacao").GetString());
        Assert.Empty(Titulos(resposta));
    }

    [Fact]
    public async Task Lancamentos_ExigeLogin()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(U("/v1/museion/lancamentos"), Ct)).StatusCode);
    }

    [Fact]
    public async Task Onboarding_ContaNovaComecaPendente_EConcluirEhDefinitivo()
    {
        var client = await factory.ClienteAutenticadoAsync();
        Assert.True((await (await client.GetAsync(U("/v1/eu"), Ct)).LerJsonAsync()).GetProperty("onboardingPendente").GetBoolean());

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync(U("/v1/eu/onboarding/concluir"), null, Ct)).StatusCode);
        Assert.False((await (await client.GetAsync(U("/v1/eu"), Ct)).LerJsonAsync()).GetProperty("onboardingPendente").GetBoolean());

        // Repetir não reabre nem quebra.
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync(U("/v1/eu/onboarding/concluir"), null, Ct)).StatusCode);
        Assert.False((await (await client.GetAsync(U("/v1/eu"), Ct)).LerJsonAsync()).GetProperty("onboardingPendente").GetBoolean());
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().PostAsync(U("/v1/eu/onboarding/concluir"), null, Ct)).StatusCode);
    }
}
