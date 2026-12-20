using Clio.Domain.Acervos;
using Clio.Domain.Obras;

namespace Clio.Domain.Tests.Obras;

public sealed class ValidacaoObraTests
{
    private const int AnoAtual = 2026;

    private static Dictionary<string, string[]> Validar(NovaObra obra) => ValidacaoObra.Validar(obra, AnoAtual);

    [Fact]
    public void Livro_completo_e_valido()
    {
        var livro = new NovaObra(TipoObra.Livro, "Dom Casmurro", Ano: 1899, TotalPaginas: 256,
            Creditos: [new("Machado de Assis", PapelCredito.Autor)], Isbn: "978-85-359-0277-8");

        Assert.Empty(Validar(livro));
    }

    [Fact]
    public void Filme_e_serie_validos()
    {
        Assert.Empty(Validar(new NovaObra(TipoObra.Filme, "Central do Brasil", Ano: 1998, DuracaoMin: 113,
            Creditos: [new("Walter Salles", PapelCredito.Diretor)])));

        Assert.Empty(Validar(new NovaObra(TipoObra.Serie, "Roma", Ano: 2005,
            SituacaoPublicacao: SituacaoPublicacao.Finalizada,
            Temporadas: [new(1, 12), new(2, 10, DuracaoMediaEpisodioMin: 55)])));
    }

    [Fact]
    public void Titulo_e_obrigatorio()
    {
        Assert.Contains("titulo", Validar(new NovaObra(TipoObra.Livro, "   ")).Keys);
    }

    [Theory]
    [InlineData(-750, true)] // Ilíada, c. 750 a.C.
    [InlineData(-3001, false)]
    [InlineData(0, false)] // não existe ano zero
    [InlineData(2031, true)]
    [InlineData(2032, false)]
    public void Ano_aceita_antes_de_cristo_e_ate_cinco_anos_a_frente(int ano, bool valido)
    {
        var erros = Validar(new NovaObra(TipoObra.Livro, "Ilíada", Ano: ano));
        Assert.Equal(valido, !erros.ContainsKey("ano"));
    }

    [Fact]
    public void Campos_de_outro_acervo_sao_recusados()
    {
        var erros = Validar(new NovaObra(TipoObra.Filme, "Cidade de Deus", TotalPaginas: 300, Isbn: "9788535902771",
            SituacaoPublicacao: SituacaoPublicacao.Finalizada, Temporadas: [new(1, 10)]));

        Assert.Equal(["isbn", "situacaoPublicacao", "temporadas", "totalPaginas"], erros.Keys.Order());
    }

    [Fact]
    public void Serie_exige_temporada_e_situacao()
    {
        var erros = Validar(new NovaObra(TipoObra.Serie, "Os Normais"));

        Assert.Contains("temporadas", erros.Keys);
        Assert.Contains("situacaoPublicacao", erros.Keys);
    }

    [Fact]
    public void Temporadas_repetidas_ou_sem_episodios_sao_recusadas()
    {
        var erros = Validar(new NovaObra(TipoObra.Serie, "Série X", SituacaoPublicacao: SituacaoPublicacao.EmAndamento,
            Temporadas: [new(1, 10), new(1, 8), new(2, 0)]));

        var mensagens = erros["temporadas"];
        Assert.Contains(mensagens, m => m.Contains("mesmo número", StringComparison.Ordinal));
        Assert.Contains(mensagens, m => m.Contains("Temporada 2", StringComparison.Ordinal));
    }

    [Fact]
    public void Papel_de_credito_precisa_ser_do_acervo()
    {
        var erros = Validar(new NovaObra(TipoObra.Livro, "Livro", Creditos: [new("Fulano", PapelCredito.Diretor)]));

        Assert.Contains("creditos", erros.Keys);
    }

    [Fact]
    public void Isbn_invalido_e_recusado()
    {
        Assert.Contains("isbn", Validar(new NovaObra(TipoObra.Livro, "Livro", Isbn: "978-85-359-0277-1")).Keys);
    }
}
