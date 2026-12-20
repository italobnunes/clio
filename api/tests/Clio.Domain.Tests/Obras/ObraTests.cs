using Clio.Domain.Acervos;
using Clio.Domain.Obras;

namespace Clio.Domain.Tests.Obras;

public sealed class ObraTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Obra_manual_nasce_pendente_e_so_quem_criou_ve()
    {
        var autor = Guid.NewGuid();
        var obra = Obra.CriarManual(new NovaObra(TipoObra.Livro, "Ilíada", Ano: -750), [], [], autor, Agora);

        Assert.Equal(StatusValidacao.Pendente, obra.StatusValidacao);
        Assert.True(obra.VisivelPara(autor));
        Assert.False(obra.VisivelPara(Guid.NewGuid()));
    }

    [Fact]
    public void Guarda_titulos_normalizados_e_descarta_original_igual()
    {
        var obra = Obra.CriarManual(new NovaObra(TipoObra.Filme, "  Amélie  Poulain ", TituloOriginal: "amélie poulain"), [], [], Guid.NewGuid(), Agora);

        Assert.Equal("Amélie Poulain", obra.Titulo);
        Assert.Null(obra.TituloOriginal);
        Assert.Equal("amelie poulain", obra.TituloNormalizado);
    }

    [Fact]
    public void Isbn_vira_id_externo_em_isbn13()
    {
        var obra = Obra.CriarManual(new NovaObra(TipoObra.Livro, "Livro", Isbn: "0-306-40615-2"), [], [], Guid.NewGuid(), Agora);

        var id = Assert.Single(obra.IdsExternos);
        Assert.Equal(FonteExterna.Isbn, id.Fonte);
        Assert.Equal("9780306406157", id.Valor);
    }

    [Fact]
    public void Temporadas_ficam_em_ordem_e_somam_episodios()
    {
        var obra = Obra.CriarManual(new NovaObra(TipoObra.Serie, "Série", SituacaoPublicacao: SituacaoPublicacao.Finalizada,
            Temporadas: [new(2, 8), new(1, 10)]), [], [], Guid.NewGuid(), Agora);

        Assert.Equal([1, 2], obra.Temporadas.Select(t => t.Numero));
        Assert.Equal(18, obra.TotalEpisodios);
    }

    [Fact]
    public void Creditos_repetidos_sao_unidos_mantendo_a_ordem()
    {
        var machado = Pessoa.Criar("Machado de Assis");
        var obra = Obra.CriarManual(new NovaObra(TipoObra.Livro, "Dom Casmurro"),
            [(machado, PapelCredito.Autor), (machado, PapelCredito.Autor)], [], Guid.NewGuid(), Agora);

        var credito = Assert.Single(obra.Creditos);
        Assert.Equal(0, credito.Ordem);
    }
}
