using Clio.Domain.Acervos;
using Clio.Domain.Biblioteca;
using Clio.Domain.Contas;
using Clio.Domain.Obras;

namespace Clio.Domain.Tests.Biblioteca;

public sealed class AnotacaoTests
{
    private static readonly DateOnly Hoje = new(2026, 12, 21);
    private static readonly DateTimeOffset Agora = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);
    private static readonly ObraProgresso Livro = new(TipoObra.Livro, 300, null, [], null);
    private static readonly ObraProgresso Serie = new(TipoObra.Serie, null, null, [(1, 8), (2, 10)], SituacaoPublicacao.Finalizada);

    private static Registro Novo(ObraProgresso obra, StatusRegistro status = StatusRegistro.EmCurso)
    {
        Assert.Null(Registro.Criar(Guid.NewGuid(), Guid.NewGuid(), obra, status, null, Hoje, Agora, out var registro));
        return registro!;
    }

    private static Anotacao Anotar(
        Registro registro, ObraProgresso obra, string texto = "Aquiles se recusa a lutar.", bool spoiler = false,
        Ancora? ancora = null, TipoAnotacao tipo = TipoAnotacao.Durante, IReadOnlyCollection<Anotacao>? doCiclo = null)
    {
        Assert.Null(Anotacao.Criar(registro, obra, doCiclo ?? [], tipo, texto, spoiler, ancora, Agora, out var anotacao));
        return anotacao!;
    }

    private static FalhaRegistro.DadoInvalido Falha(
        Registro registro, ObraProgresso obra, string? texto, TipoAnotacao tipo = TipoAnotacao.Durante,
        Ancora? ancora = null, IReadOnlyCollection<Anotacao>? doCiclo = null) =>
        Assert.IsType<FalhaRegistro.DadoInvalido>(Anotacao.Criar(registro, obra, doCiclo ?? [], tipo, texto, false, ancora, Agora, out _));

    [Fact]
    public void Durante_sem_ancora_fica_no_ponto_atual()
    {
        var registro = Novo(Livro);
        Assert.Null(registro.AtualizarProgresso(Livro, 140, null, null, Hoje, Agora));

        var anotacao = Anotar(registro, Livro, "  Heitor e Andrômaca.  ");

        Assert.Equal(new Ancora(ModoProgresso.Paginas, 140), anotacao.Ancora);
        Assert.Equal("Heitor e Andrômaca.", anotacao.Texto);
        Assert.Equal(registro.CicloAtual.Id, anotacao.CicloId);
        Assert.Equal(VisibilidadeAnotacao.Privada, anotacao.Visibilidade);
    }

    [Fact]
    public void Texto_vazio_ou_longo_demais_e_recusado()
    {
        var registro = Novo(Livro);

        Assert.Equal("texto", Falha(registro, Livro, "   ").Campo);
        Assert.Equal("texto", Falha(registro, Livro, new string('a', Anotacao.TextoMaximoDurante + 1)).Campo);
        Assert.Contains("1.000", Falha(registro, Livro, new string('a', 1_001)).Mensagem, StringComparison.Ordinal);
        Anotar(registro, Livro, new string('a', Anotacao.TextoMaximoDurante));
    }

    [Fact]
    public void Ancora_fora_do_acervo_ou_alem_do_fim_e_recusada()
    {
        var registro = Novo(Livro);

        Assert.Equal("ancora", Falha(registro, Livro, "x", ancora: new Ancora(ModoProgresso.Episodios, 3)).Campo);
        Assert.Equal("ancora", Falha(registro, Livro, "x", ancora: new Ancora(ModoProgresso.Paginas, 301)).Campo);
        Assert.Equal("ancora", Falha(registro, Livro, "x", ancora: new Ancora(ModoProgresso.Percentual, -1)).Campo);
    }

    [Fact]
    public void Final_so_depois_de_concluir_uma_por_ciclo_e_com_ate_5000()
    {
        var registro = Novo(Livro);
        Assert.Equal("tipo", Falha(registro, Livro, "Obra-prima.", TipoAnotacao.Final).Campo);

        Assert.Null(registro.MudarStatus(Livro, StatusRegistro.Concluido, null, null, Hoje, Agora));
        var final = Anotar(registro, Livro, new string('a', Anotacao.TextoMaximoFinal), tipo: TipoAnotacao.Final);

        Assert.Null(final.Ancora);
        Assert.Equal("tipo", Falha(registro, Livro, "Outra.", TipoAnotacao.Final, doCiclo: [final]).Campo);
        Assert.Equal("ancora", Falha(registro, Livro, "x", TipoAnotacao.Final, new Ancora(ModoProgresso.Paginas, 1)).Campo);
    }

    [Fact]
    public void Editar_muda_o_que_veio_e_marca_editada_so_se_mudou()
    {
        var registro = Novo(Livro);
        var anotacao = Anotar(registro, Livro, "Primeira ideia.");

        Assert.Null(anotacao.Editar("Primeira ideia.", false, null, Livro, registro.CicloAtual, Agora));
        Assert.Null(anotacao.EditadaEm);

        Assert.Null(anotacao.Editar(null, true, new Ancora(ModoProgresso.Paginas, 50), Livro, registro.CicloAtual, Agora.AddHours(1)));
        Assert.Equal("Primeira ideia.", anotacao.Texto);
        Assert.True(anotacao.Spoiler);
        Assert.Equal(new Ancora(ModoProgresso.Paginas, 50), anotacao.Ancora);
        Assert.Equal(Agora.AddHours(1), anotacao.EditadaEm);
        Assert.IsType<FalhaRegistro.DadoInvalido>(anotacao.Editar("", null, null, Livro, registro.CicloAtual, Agora));
    }

    // ---------- Selo ----------

    [Fact]
    public void Marcada_como_spoiler_fica_selada_ate_concluir_no_modo_automatico()
    {
        var registro = Novo(Livro);
        var anotacao = Anotar(registro, Livro, spoiler: true);

        Assert.Equal(SeloAnotacao.Spoiler, anotacao.SeloPara(registro, Livro, ModoSpoiler.AutoConcluidas));

        Assert.Null(registro.MudarStatus(Livro, StatusRegistro.Concluido, null, null, Hoje, Agora));
        Assert.Null(anotacao.SeloPara(registro, Livro, ModoSpoiler.AutoConcluidas));
        Assert.Equal(SeloAnotacao.Spoiler, anotacao.SeloPara(registro, Livro, ModoSpoiler.SempreOcultar));
        Assert.Null(anotacao.SeloPara(registro, Livro, ModoSpoiler.NuncaOcultar));
    }

    [Fact]
    public void A_frente_do_progresso_fica_selada_mesmo_sem_marca()
    {
        var registro = Novo(Livro);
        Assert.Null(registro.AtualizarProgresso(Livro, 100, null, null, Hoje, Agora));
        var adiante = Anotar(registro, Livro, ancora: new Ancora(ModoProgresso.Paginas, 300));
        var atras = Anotar(registro, Livro, ancora: new Ancora(ModoProgresso.Paginas, 100));

        Assert.Equal(SeloAnotacao.AFrente, adiante.SeloPara(registro, Livro, ModoSpoiler.AutoConcluidas));
        Assert.Null(atras.SeloPara(registro, Livro, ModoSpoiler.AutoConcluidas));
        Assert.Null(adiante.SeloPara(registro, Livro, ModoSpoiler.NuncaOcultar));

        Assert.Null(registro.AtualizarProgresso(Livro, 300, null, null, Hoje, Agora));
        Assert.Null(adiante.SeloPara(registro, Livro, ModoSpoiler.AutoConcluidas));
    }

    [Fact]
    public void Na_releitura_as_anotacoes_da_primeira_leitura_a_frente_ficam_seladas()
    {
        var registro = Novo(Livro);
        Assert.Null(registro.AtualizarProgresso(Livro, 250, null, null, Hoje, Agora));
        var daPrimeira = Anotar(registro, Livro);
        Assert.Null(registro.MudarStatus(Livro, StatusRegistro.Concluido, null, null, Hoje, Agora));
        var resenha = Anotar(registro, Livro, "Releria.", tipo: TipoAnotacao.Final);
        Assert.Null(daPrimeira.SeloPara(registro, Livro, ModoSpoiler.AutoConcluidas));

        Assert.Null(registro.ConsumirDeNovo(null, Hoje, Agora));
        Assert.Null(registro.AtualizarProgresso(Livro, 30, null, null, Hoje, Agora));

        Assert.Equal(SeloAnotacao.AFrente, daPrimeira.SeloPara(registro, Livro, ModoSpoiler.AutoConcluidas));
        Assert.Equal(SeloAnotacao.AFrente, resenha.SeloPara(registro, Livro, ModoSpoiler.AutoConcluidas));
    }

    [Fact]
    public void Percentual_e_paginas_se_comparam_e_minutos_nao()
    {
        var registro = Novo(Livro);
        Assert.Null(registro.AtualizarProgresso(Livro, 150, null, null, Hoje, Agora)); // metade
        var em60 = Anotar(registro, Livro, ancora: new Ancora(ModoProgresso.Percentual, 60));
        var em40 = Anotar(registro, Livro, ancora: new Ancora(ModoProgresso.Percentual, 40));
        var emMinutos = Anotar(registro, Livro, ancora: new Ancora(ModoProgresso.Minutos, 9_000));

        Assert.Equal(SeloAnotacao.AFrente, em60.SeloPara(registro, Livro, ModoSpoiler.AutoConcluidas));
        Assert.Null(em40.SeloPara(registro, Livro, ModoSpoiler.AutoConcluidas));
        Assert.Null(emMinutos.SeloPara(registro, Livro, ModoSpoiler.AutoConcluidas));
    }

    [Fact]
    public void Serie_compara_pelo_indice_absoluto_do_episodio()
    {
        var registro = Novo(Serie);
        Assert.Null(registro.AtualizarProgresso(Serie, 5, null, null, Hoje, Agora)); // T1E05
        var t2e01 = Anotar(registro, Serie, ancora: new Ancora(ModoProgresso.Episodios, 9));

        Assert.Equal(SeloAnotacao.AFrente, t2e01.SeloPara(registro, Serie, ModoSpoiler.AutoConcluidas));
        Assert.Equal(SeloAnotacao.AFrente, t2e01.SeloPara(registro, Serie, ModoSpoiler.SempreOcultar));
    }
}
