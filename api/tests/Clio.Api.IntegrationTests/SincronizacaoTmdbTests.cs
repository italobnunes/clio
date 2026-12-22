using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Clio.Domain.Acervos;
using Clio.Domain.Obras;
using Clio.Infrastructure.Catalogo;
using Clio.Infrastructure.Obras;
using Clio.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Clio.Api.IntegrationTests.Apoio;

namespace Clio.Api.IntegrationTests;

/// <summary>Job que atualiza as obras do TMDB antes do prazo dos termos (docs/10 §3.5, entrega 1.15).</summary>
public sealed class SincronizacaoTmdbTests(ClioApiFactory factory) : IClassFixture<ClioApiFactory>
{
    private sealed class CatalogoFalso : ICatalogoExterno
    {
        public Dictionary<string, DetalheExterno> Detalhes { get; } = [];

        public FonteExterna Fonte => FonteExterna.Tmdb;

        public IReadOnlySet<TipoObra> Tipos { get; } = new HashSet<TipoObra> { TipoObra.Filme, TipoObra.Serie };

        public Task<IReadOnlyList<ObraExterna>> BuscarAsync(string termo, TipoObra? tipo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ObraExterna>>([]);

        public Task<DetalheExterno?> ObterAsync(string idExterno, CancellationToken ct) =>
            Task.FromResult(Detalhes.GetValueOrDefault(idExterno));
    }

    private readonly CatalogoFalso _catalogo = new();
    private WebApplicationFactory<Program>? _comCatalogo;

    private WebApplicationFactory<Program> ComCatalogo() =>
        _comCatalogo ??= factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<ICatalogoExterno>(_catalogo)));

    private async Task<HttpClient> Cliente()
    {
        var autenticado = await factory.ClienteAutenticadoAsync("Heródoto");
        var client = ComCatalogo().CreateClient();
        client.DefaultRequestHeaders.Authorization = autenticado.DefaultRequestHeaders.Authorization;
        return client;
    }

    private static string NovoId(string tipo) => $"{tipo}/{Random.Shared.Next(1, int.MaxValue)}";

    private static async Task<JsonElement> Importar(HttpClient client, string id) =>
        await (await client.PostAsJsonAsync(new Uri("/v1/obras/importar", UriKind.Relative), new { fonte = "tmdb", idExterno = id }, Ct))
            .LerJsonAsync(HttpStatusCode.Created);

    private async Task Envelhecer(string obraId, int dias)
    {
        await using var escopo = factory.Services.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<ClioDbContext>();
        var id = Guid.Parse(obraId);
        await db.Database.ExecuteSqlAsync($"update obras set sincronizada_em = now() - make_interval(days => {dias}) where id = {id}", Ct);
    }

    private async Task<ResumoSincronizacao> Sincronizar()
    {
        await using var escopo = ComCatalogo().Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<ServicoObras>().SincronizarDesatualizadasAsync(Ct);
    }

    private static async Task<JsonElement> Obra(HttpClient client, string id) =>
        await (await client.GetAsync(new Uri($"/v1/obras/{id}", UriKind.Relative), Ct)).LerJsonAsync();

    [Fact]
    public async Task Serie_em_andamento_ganha_episodios_e_temporadas_sem_perder_os_que_a_fonte_reduziu()
    {
        var client = await Cliente();
        var id = NovoId("serie");
        _catalogo.Detalhes[id] = new DetalheExterno(
            new NovaObra(TipoObra.Serie, "Ruptura", Ano: 2022, SituacaoPublicacao: SituacaoPublicacao.EmAndamento,
                Temporadas: [new NovaTemporada(1, 9), new NovaTemporada(2, 10)],
                Creditos: [new NovoCredito("Dan Erickson", PapelCredito.Criador), new NovoCredito("Adam Scott", PapelCredito.Elenco)],
                Generos: ["drama"]),
            null);
        var obraId = (await Importar(client, id)).GetProperty("id").GetString()!;

        // A fonte mudou: temporada nova, um episódio a menos na 1ª (fica o maior), elenco e gênero novos.
        _catalogo.Detalhes[id] = new DetalheExterno(
            new NovaObra(TipoObra.Serie, "Ruptura", "Severance", 2022, "Sinopse nova.", SituacaoPublicacao: SituacaoPublicacao.EmAndamento,
                Temporadas: [new NovaTemporada(1, 8), new NovaTemporada(2, 10), new NovaTemporada(3, 10)],
                Creditos: [new NovoCredito("Adam Scott", PapelCredito.Elenco), new NovoCredito("Britt Lower", PapelCredito.Elenco)],
                Generos: ["drama", "ficcao-cientifica"]),
            "https://image.tmdb.org/t/p/w342/nova.jpg");

        // Sincronizada há 3 dias: ainda não é hora.
        await Envelhecer(obraId, 3);
        await Sincronizar();
        Assert.Equal(2, (await Obra(client, obraId)).GetProperty("temporadas").GetArrayLength());

        // Série em andamento sincronizada há 8 dias: atualiza.
        await Envelhecer(obraId, 8);
        var resumo = await Sincronizar();
        Assert.True(resumo.ComEpisodiosNovos >= 1);

        var obra = await Obra(client, obraId);
        Assert.Equal("Severance", obra.GetProperty("tituloOriginal").GetString());
        Assert.Equal("Sinopse nova.", obra.GetProperty("sinopse").GetString());
        Assert.Equal([9, 10, 10], obra.GetProperty("temporadas").EnumerateArray().Select(t => t.GetProperty("totalEpisodios").GetInt32()));
        Assert.Equal(["Adam Scott", "Britt Lower"], obra.GetProperty("creditos").EnumerateArray().Select(c => c.GetProperty("nome").GetString()));
        Assert.Equal(["drama", "ficcao-cientifica"], obra.GetProperty("generos").EnumerateArray().Select(g => g.GetProperty("slug").GetString()).Order());
        Assert.Equal("https://image.tmdb.org/t/p/w342/nova.jpg", obra.GetProperty("capa").GetProperty("url").GetString());
    }

    [Fact]
    public async Task Filme_so_e_atualizado_perto_dos_6_meses_e_o_que_sumiu_da_fonte_fica_como_esta()
    {
        var client = await Cliente();
        var id = NovoId("filme");
        _catalogo.Detalhes[id] = new DetalheExterno(new NovaObra(TipoObra.Filme, "Anatomia de uma Queda", Ano: 2023, DuracaoMin: 151), null);
        var obraId = (await Importar(client, id)).GetProperty("id").GetString()!;
        var sumiuId = NovoId("filme");
        _catalogo.Detalhes[sumiuId] = new DetalheExterno(new NovaObra(TipoObra.Filme, "Filme que some", Ano: 2020), null);
        var sumiuObraId = (await Importar(client, sumiuId)).GetProperty("id").GetString()!;

        _catalogo.Detalhes[id] = new DetalheExterno(new NovaObra(TipoObra.Filme, "Anatomia de uma Queda", Ano: 2023, DuracaoMin: 152), null);
        _catalogo.Detalhes.Remove(sumiuId);

        await Envelhecer(obraId, 100);
        await Sincronizar();
        Assert.Equal(151, (await Obra(client, obraId)).GetProperty("duracaoMin").GetInt32());

        await Envelhecer(obraId, 160);
        await Envelhecer(sumiuObraId, 160);
        var resumo = await Sincronizar();
        Assert.Equal(152, (await Obra(client, obraId)).GetProperty("duracaoMin").GetInt32());
        Assert.True(resumo.SemDados >= 1);
        Assert.Equal("Filme que some", (await Obra(client, sumiuObraId)).GetProperty("titulo").GetString());
    }
}
