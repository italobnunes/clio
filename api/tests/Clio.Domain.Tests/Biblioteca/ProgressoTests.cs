using Clio.Domain.Acervos;
using Clio.Domain.Biblioteca;
using Clio.Domain.Obras;

namespace Clio.Domain.Tests.Biblioteca;

public sealed class ProgressoTests
{
    private static readonly DateOnly Hoje = new(2026, 12, 21);
    private static readonly DateTimeOffset Agora = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);

    private static readonly ObraProgresso Livro = new(TipoObra.Livro, 300, null, [], null);
    private static readonly ObraProgresso LivroSemPaginas = new(TipoObra.Livro, null, null, [], null);
    private static readonly ObraProgresso Filme = new(TipoObra.Filme, null, 113, [], null);

    private static ObraProgresso Serie(SituacaoPublicacao? situacao, params (int, int)[] temporadas) =>
        new(TipoObra.Serie, null, null, temporadas, situacao);

    private static Registro Novo(ObraProgresso obra, StatusRegistro status = StatusRegistro.Desejado)
    {
        Assert.Null(Registro.Criar(Guid.NewGuid(), Guid.NewGuid(), obra, status, null, Hoje, Agora, out var registro));
        return registro!;
    }

    private static void Andar(Registro registro, ObraProgresso obra, int valor, ModoProgresso? modo = null, int? totalPaginas = null) =>
        Assert.Null(registro.AtualizarProgresso(obra, valor, modo, totalPaginas, Hoje, Agora));

    // ---------- Livro ----------

    [Fact]
    public void Atualizar_um_desejado_o_poe_em_curso_e_marca_o_inicio()
    {
        var registro = Novo(Livro);

        Andar(registro, Livro, 40);

        Assert.Equal(StatusRegistro.EmCurso, registro.Status);
        Assert.Equal(DataAproximada.Dia(Hoje), registro.CicloAtual.Inicio);
        Assert.Equal((StatusRegistro.Desejado, StatusRegistro.EmCurso), (registro.Eventos[^1].De!.Value, registro.Eventos[^1].Para));
        var ponto = Assert.Single(registro.Progresso);
        Assert.Equal((ModoProgresso.Paginas, 40, (int?)40), (ponto.Modo, ponto.Valor, ponto.Delta));
    }

    [Theory]
    [InlineData(StatusRegistro.EmPausa)]
    [InlineData(StatusRegistro.Abandonado)]
    public void Atualizar_um_pausado_ou_abandonado_retoma(StatusRegistro status)
    {
        var registro = Novo(Livro, StatusRegistro.EmCurso);
        Assert.Null(registro.MudarStatus(Livro, status, null, null, Hoje, Agora));

        Andar(registro, Livro, 10);

        Assert.Equal(StatusRegistro.EmCurso, registro.Status);
        Assert.Null(registro.CicloAtual.MotivoAbandono);
    }

    [Fact]
    public void Voltar_paginas_gera_delta_negativo_e_repetir_o_valor_nao_gera_historico()
    {
        var registro = Novo(Livro, StatusRegistro.EmCurso);
        Andar(registro, Livro, 120);
        Andar(registro, Livro, 100);
        Andar(registro, Livro, 100);

        Assert.Equal([120, -20], registro.Progresso.Select(p => p.Delta!.Value));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(301)]
    public void Pagina_fora_do_livro_e_recusada(int valor)
    {
        var registro = Novo(Livro, StatusRegistro.EmCurso);

        var falha = registro.AtualizarProgresso(Livro, valor, null, null, Hoje, Agora);

        Assert.Equal("valor", Assert.IsType<FalhaRegistro.DadoInvalido>(falha).Campo);
        Assert.Empty(registro.Progresso);
    }

    [Fact]
    public void Total_da_edicao_vale_para_o_ciclo_e_passa_para_a_releitura()
    {
        var registro = Novo(Livro, StatusRegistro.EmCurso);

        Andar(registro, Livro, 410, totalPaginas: 420);
        Assert.Null(registro.MudarStatus(Livro, StatusRegistro.Concluido, null, null, Hoje, Agora));
        Assert.Null(registro.ConsumirDeNovo(null, Hoje, Agora));

        Assert.Equal(420, registro.CicloAtual.TotalPersonalizado);
        Assert.Equal(0, registro.CicloAtual.ProgressoAtual);
        Assert.Equal(420, Livro.Total(ModoProgresso.Paginas, registro.CicloAtual.TotalPersonalizado));
    }

    [Fact]
    public void Sem_total_conhecido_aceita_ate_o_limite()
    {
        var registro = Novo(LivroSemPaginas, StatusRegistro.EmCurso);

        Andar(registro, LivroSemPaginas, 5_000);

        Assert.NotNull(registro.AtualizarProgresso(LivroSemPaginas, ObraProgresso.ValorMaximo + 1, null, null, Hoje, Agora));
    }

    [Fact]
    public void Percentual_vira_paginas_no_delta()
    {
        var registro = Novo(Livro, StatusRegistro.EmCurso);
        Andar(registro, Livro, 30); // 30 páginas

        Andar(registro, Livro, 50, ModoProgresso.Percentual); // 50% de 300 = 150 páginas

        Assert.Equal(ModoProgresso.Percentual, registro.CicloAtual.ModoProgresso);
        Assert.Equal(120, registro.Progresso[^1].Delta);
    }

    [Fact]
    public void Percentual_sem_total_e_troca_para_minutos_nao_tem_delta()
    {
        var registro = Novo(LivroSemPaginas, StatusRegistro.EmCurso);
        Andar(registro, LivroSemPaginas, 20, ModoProgresso.Percentual);
        Andar(registro, LivroSemPaginas, 25, ModoProgresso.Percentual);
        Andar(registro, LivroSemPaginas, 90, ModoProgresso.Minutos);

        Assert.All(registro.Progresso, p => Assert.Null(p.Delta));
    }

    [Fact]
    public void Modo_e_total_de_paginas_valem_por_acervo()
    {
        var filme = Novo(Filme, StatusRegistro.EmCurso);
        var serie = Novo(Serie(SituacaoPublicacao.Finalizada, (1, 10)), StatusRegistro.EmCurso);

        Assert.Equal("modo", Assert.IsType<FalhaRegistro.DadoInvalido>(
            filme.AtualizarProgresso(Filme, 10, ModoProgresso.Paginas, null, Hoje, Agora)).Campo);
        Assert.Equal("totalPaginas", Assert.IsType<FalhaRegistro.DadoInvalido>(
            serie.AtualizarProgresso(Serie(SituacaoPublicacao.Finalizada, (1, 10)), 1, null, 200, Hoje, Agora)).Campo);
    }

    [Fact]
    public void Concluido_nao_recebe_progresso()
    {
        var registro = Novo(Livro, StatusRegistro.Concluido);

        Assert.False(registro.PodeAtualizarProgresso(Livro));
        Assert.IsType<FalhaRegistro.TransicaoInvalida>(registro.AtualizarProgresso(Livro, 10, null, null, Hoje, Agora));
    }

    // ---------- Filme ----------

    [Fact]
    public void Filme_conta_minutos_ate_a_duracao()
    {
        var registro = Novo(Filme, StatusRegistro.EmCurso);

        Andar(registro, Filme, 47);

        Assert.Equal(ModoProgresso.Minutos, registro.CicloAtual.ModoProgresso);
        Assert.NotNull(registro.AtualizarProgresso(Filme, 114, null, null, Hoje, Agora));
    }

    // ---------- Série ----------

    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(8, 1, 8)]
    [InlineData(9, 2, 1)]
    [InlineData(18, 2, 10)]
    public void Episodio_absoluto_vira_temporada_e_episodio(int indice, int temporada, int episodio)
    {
        var obra = Serie(null, (1, 8), (2, 10));

        Assert.Equal((temporada, episodio), obra.Posicao(indice));
    }

    [Fact]
    public void Fora_da_serie_nao_ha_posicao()
    {
        var obra = Serie(null, (1, 8));

        Assert.Null(obra.Posicao(0));
        Assert.Null(obra.Posicao(9));
    }

    [Fact]
    public void Serie_episodio_a_episodio_gera_um_ponto_por_episodio()
    {
        var obra = Serie(SituacaoPublicacao.Finalizada, (1, 3), (2, 3));
        var registro = Novo(obra);

        for (var e = 1; e <= 6; e++)
        {
            Andar(registro, obra, e);
        }

        Assert.Equal(6, registro.Progresso.Count);
        Assert.All(registro.Progresso, p => Assert.Equal(1, p.Delta));
        Assert.NotNull(registro.AtualizarProgresso(obra, 7, null, null, Hoje, Agora));
    }

    [Fact]
    public void Serie_sem_temporadas_nao_tem_progresso()
    {
        var obra = Serie(SituacaoPublicacao.EmAndamento);
        var registro = Novo(obra, StatusRegistro.EmCurso);

        Assert.False(registro.PodeAtualizarProgresso(obra));
        Assert.IsType<FalhaRegistro.DadoInvalido>(registro.AtualizarProgresso(obra, 0, null, null, Hoje, Agora));
    }

    [Fact]
    public void Concluir_serie_em_andamento_fica_em_dia_no_ultimo_episodio()
    {
        var obra = Serie(SituacaoPublicacao.EmAndamento, (1, 8), (2, 4));
        var registro = Novo(obra, StatusRegistro.EmCurso);
        Andar(registro, obra, 12);

        Assert.Null(registro.MudarStatus(obra, StatusRegistro.Concluido, null, null, Hoje, Agora));

        Assert.True(registro.EstaEmDia(obra));
        Assert.Equal(Hoje, registro.CicloAtual.EmDiaDesde);
        Assert.False(registro.TemNovidade(obra));
        Assert.False(registro.PodeAtualizarProgresso(obra));
    }

    [Fact]
    public void Concluir_direto_uma_serie_em_andamento_ja_fica_em_dia()
    {
        var obra = Serie(SituacaoPublicacao.EmAndamento, (1, 8));

        var registro = Novo(obra, StatusRegistro.Concluido);

        Assert.True(registro.EstaEmDia(obra));
        Assert.Equal(8, registro.CicloAtual.ProgressoAtual);
    }

    [Fact]
    public void Serie_finalizada_concluida_nao_fica_em_dia_e_a_marca_some_quando_finaliza()
    {
        var finalizada = Serie(SituacaoPublicacao.Finalizada, (1, 8));
        Assert.False(Novo(finalizada, StatusRegistro.Concluido).EstaEmDia(finalizada));

        var emAndamento = Serie(SituacaoPublicacao.EmAndamento, (1, 8));
        var registro = Novo(emAndamento, StatusRegistro.Concluido);
        Assert.True(registro.EstaEmDia(emAndamento));
        Assert.False(registro.EstaEmDia(Serie(SituacaoPublicacao.Finalizada, (1, 8))));
    }

    [Fact]
    public void Novidade_reabre_o_mesmo_ciclo_e_guarda_quando_ficou_em_dia()
    {
        var antes = Serie(SituacaoPublicacao.EmAndamento, (1, 8));
        var registro = Novo(antes, StatusRegistro.Concluido);
        var depois = Serie(SituacaoPublicacao.EmAndamento, (1, 8), (2, 6)); // saiu a 2ª temporada

        Assert.True(registro.TemNovidade(depois));
        Andar(registro, depois, 9);

        Assert.Equal(StatusRegistro.EmCurso, registro.Status);
        Assert.Single(registro.Ciclos);
        Assert.Null(registro.CicloAtual.Fim);
        Assert.Equal(Hoje, registro.CicloAtual.EmDiaDesde);
        Assert.Equal((StatusRegistro.Concluido, StatusRegistro.EmCurso), (registro.Eventos[^1].De!.Value, registro.Eventos[^1].Para));
        Assert.Equal(1, registro.Progresso[^1].Delta);
    }

    [Fact]
    public void Novidade_nao_reabre_voltando_episodios()
    {
        var registro = Novo(Serie(SituacaoPublicacao.EmAndamento, (1, 8)), StatusRegistro.Concluido);
        var depois = Serie(SituacaoPublicacao.EmAndamento, (1, 8), (2, 6));

        Assert.IsType<FalhaRegistro.TransicaoInvalida>(registro.AtualizarProgresso(depois, 8, null, null, Hoje, Agora));
        Assert.Equal(StatusRegistro.Concluido, registro.Status);
    }
}
