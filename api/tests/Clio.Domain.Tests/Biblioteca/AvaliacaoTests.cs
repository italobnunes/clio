using Clio.Domain.Acervos;
using Clio.Domain.Biblioteca;

namespace Clio.Domain.Tests.Biblioteca;

/// <summary>Ritual de encerramento (docs/04 §1.4) e avaliação (docs/04 §5).</summary>
public sealed class AvaliacaoTests
{
    private static readonly DateOnly Hoje = new(2026, 12, 21);
    private static readonly DateTimeOffset Agora = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Depois = Agora.AddHours(1);
    private static readonly ObraProgresso Livro = new(TipoObra.Livro, 300, null, [], null);

    private static Registro Novo(StatusRegistro status, DataAproximada? data = null)
    {
        Assert.Null(Registro.Criar(Guid.NewGuid(), Guid.NewGuid(), Livro, status, data, Hoje, Agora, out var registro));
        return registro!;
    }

    private static DataAproximada Dia(int ano, int mes, int dia) => DataAproximada.Dia(new DateOnly(ano, mes, dia));

    // ---------- Nota ----------

    [Theory]
    [InlineData(0.5)]
    [InlineData(3.5)]
    [InlineData(5)]
    public void Nota_em_meias_estrelas_vale(double nota)
    {
        var registro = Novo(StatusRegistro.EmCurso);
        Assert.Null(registro.Avaliar((decimal)nota, Depois));
        Assert.Equal((decimal)nota, registro.Nota);
        Assert.Equal(Depois, registro.AtualizadoEm);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.25)]
    [InlineData(3.7)]
    [InlineData(5.5)]
    [InlineData(-1)]
    public void Nota_fora_das_meias_estrelas_e_recusada(double nota)
    {
        var registro = Novo(StatusRegistro.Concluido);
        var falha = Assert.IsType<FalhaRegistro.DadoInvalido>(registro.Avaliar((decimal)nota, Depois));
        Assert.Equal("nota", falha.Campo);
        Assert.Null(registro.Nota);
    }

    [Fact]
    public void Obra_so_desejada_nao_tem_nota_mas_pode_ficar_sem()
    {
        var registro = Novo(StatusRegistro.Desejado);
        Assert.IsType<FalhaRegistro.DadoInvalido>(registro.Avaliar(4, Depois));
        Assert.Null(registro.Avaliar(null, Depois));
    }

    [Fact]
    public void Nota_cinco_e_o_selo_aclamado_e_tirar_a_nota_tira_o_selo()
    {
        var registro = Novo(StatusRegistro.Concluido);
        Assert.Null(registro.Avaliar(4.5m, Depois));
        Assert.False(registro.Aclamado);

        Assert.Null(registro.Avaliar(5, Depois));
        Assert.True(registro.Aclamado);

        Assert.Null(registro.Avaliar(null, Depois));
        Assert.False(registro.Aclamado);
        Assert.Null(registro.Nota);
    }

    [Fact]
    public void A_mesma_nota_nao_muda_a_data_de_atualizacao()
    {
        var registro = Novo(StatusRegistro.Concluido);
        Assert.Null(registro.Avaliar(4, Depois));
        Assert.Null(registro.Avaliar(4, Depois.AddDays(1)));
        Assert.Equal(Depois, registro.AtualizadoEm);
    }

    // ---------- Favorito ----------

    [Fact]
    public void Favoritar_vale_em_qualquer_status_e_desfaz()
    {
        var registro = Novo(StatusRegistro.Desejado);
        registro.Favoritar(true, Depois);
        Assert.True(registro.Favorito);
        Assert.Equal(Depois, registro.AtualizadoEm);

        registro.Favoritar(false, Depois.AddDays(1));
        Assert.False(registro.Favorito);
    }

    // ---------- Onde consumiu ----------

    [Fact]
    public void Onde_consumiu_limpa_espacos_e_repetidos_mantendo_a_ordem()
    {
        var limpas = OndeConsumiu.Normalizar(["  Kindle  do   trabalho ", "E-book", "e book", "", null, "Biblioteca"]);
        Assert.Equal(["Kindle do trabalho", "E-book", "Biblioteca"], limpas);
    }

    [Fact]
    public void Onde_consumiu_recusa_mais_de_cinco_ou_nome_longo()
    {
        Assert.Null(OndeConsumiu.Normalizar(["a", "b", "c", "d", "e", "f"]));
        Assert.Null(OndeConsumiu.Normalizar([new string('x', OndeConsumiu.NomeMaximo + 1)]));
        Assert.NotNull(OndeConsumiu.Normalizar([new string('x', OndeConsumiu.NomeMaximo)]));
    }

    [Fact]
    public void Nome_conhecido_fica_com_a_grafia_que_ja_existia()
    {
        var resolvidas = OndeConsumiu.Resolver(["netflix", "disney", "Kindle"], [.. OndeConsumiu.Padrao(TipoObra.Serie), "kindle"]);
        Assert.Equal(["Netflix", "Disney+", "kindle"], resolvidas);
    }

    [Fact]
    public void Tags_padrao_dependem_do_acervo()
    {
        Assert.Contains("Audiolivro", OndeConsumiu.Padrao(TipoObra.Livro));
        Assert.Contains("Cinema", OndeConsumiu.Padrao(TipoObra.Filme));
        Assert.DoesNotContain("Cinema", OndeConsumiu.Padrao(TipoObra.Serie));
    }

    [Fact]
    public void Onde_consumiu_fica_no_ciclo_atual()
    {
        var registro = Novo(StatusRegistro.Concluido);
        Assert.Null(registro.DefinirOndeConsumiu(["Audiolivro"], Depois));
        Assert.Null(registro.ConsumirDeNovo(null, Hoje, Depois));
        Assert.Null(registro.DefinirOndeConsumiu(["Livro físico"], Depois));

        Assert.Equal(["Livro físico"], registro.Ciclos.Single(c => c.Numero == 2).OndeConsumiu);
        Assert.Equal(["Audiolivro"], registro.Ciclos.Single(c => c.Numero == 1).OndeConsumiu);
    }

    [Fact]
    public void Onde_consumiu_nao_vale_para_obra_so_desejada_nem_acima_do_limite()
    {
        Assert.IsType<FalhaRegistro.DadoInvalido>(Novo(StatusRegistro.Desejado).DefinirOndeConsumiu(["Cinema"], Depois));
        Assert.IsType<FalhaRegistro.DadoInvalido>(
            Novo(StatusRegistro.EmCurso).DefinirOndeConsumiu(["a", "b", "c", "d", "e", "f"], Depois));
    }

    // ---------- Término ----------

    [Fact]
    public void Corrigir_o_termino_troca_a_data_e_a_precisao()
    {
        var registro = Novo(StatusRegistro.EmCurso, Dia(2026, 1, 10));
        Assert.Null(registro.MudarStatus(Livro, StatusRegistro.Concluido, null, null, Hoje, Agora));

        Assert.Null(registro.CorrigirTermino(new DataAproximada(new DateOnly(2026, 3, 1), PrecisaoData.Mes), Hoje, Depois));
        Assert.Equal(new DateOnly(2026, 3, 1), registro.CicloAtual.FimData);
        Assert.Equal(PrecisaoData.Mes, registro.CicloAtual.FimPrecisao);
    }

    [Fact]
    public void Termino_so_se_corrige_em_ciclo_concluido_e_com_data_valida()
    {
        Assert.IsType<FalhaRegistro.DadoInvalido>(Novo(StatusRegistro.EmCurso).CorrigirTermino(Dia(2026, 5, 1), Hoje, Depois));

        var registro = Novo(StatusRegistro.EmCurso, Dia(2026, 6, 1));
        Assert.Null(registro.MudarStatus(Livro, StatusRegistro.Concluido, null, null, Hoje, Agora));
        Assert.IsType<FalhaRegistro.DadoInvalido>(registro.CorrigirTermino(Dia(2026, 5, 1), Hoje, Depois)); // antes do início
        Assert.IsType<FalhaRegistro.DadoInvalido>(registro.CorrigirTermino(Dia(2026, 12, 22), Hoje, Depois)); // futuro
        Assert.Equal(Hoje, registro.CicloAtual.FimData);
    }

    [Fact]
    public void Termino_da_releitura_nao_vem_antes_do_fim_da_anterior()
    {
        var registro = Novo(StatusRegistro.Concluido, Dia(2026, 6, 1));
        Assert.Null(registro.ConsumirDeNovo(Dia(2026, 6, 1), Hoje, Agora));
        Assert.Null(registro.MudarStatus(Livro, StatusRegistro.Concluido, null, null, Hoje, Agora));

        Assert.IsType<FalhaRegistro.DadoInvalido>(registro.CorrigirTermino(new DataAproximada(new DateOnly(2025, 1, 1), PrecisaoData.Ano), Hoje, Depois));
        Assert.Null(registro.CorrigirTermino(Dia(2026, 7, 1), Hoje, Depois));
    }
}
