using Clio.Domain.Acervos;
using Clio.Domain.Biblioteca;
using Clio.Domain.Obras;

namespace Clio.Domain.Tests.Biblioteca;

public sealed class RegistroTests
{
    private static readonly DateOnly Hoje = new(2026, 12, 21);
    private static readonly DateTimeOffset Agora = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);
    private static readonly ObraProgresso Livro = new(TipoObra.Livro, 300, null, [], null);

    private static Registro Novo(StatusRegistro status = StatusRegistro.Desejado, DataAproximada? data = null)
    {
        Assert.Null(Registro.Criar(Guid.NewGuid(), Guid.NewGuid(), Livro, status, data, Hoje, Agora, out var registro));
        return registro!;
    }

    /// <summary>Leva um registro novo até <paramref name="status"/> pelo caminho mais curto.</summary>
    private static Registro Em(StatusRegistro status)
    {
        var registro = Novo(status == StatusRegistro.Desejado ? StatusRegistro.Desejado : StatusRegistro.EmCurso);
        if (status is StatusRegistro.EmPausa or StatusRegistro.Concluido or StatusRegistro.Abandonado)
        {
            Assert.Null(registro.MudarStatus(Livro, status, null, null, Hoje, Agora));
        }

        Assert.Equal(status, registro.Status);
        return registro;
    }

    // ---------- Máquina de estados (docs/04 §1.3) ----------

    public static TheoryData<StatusRegistro, StatusRegistro, bool> TodosOsPares()
    {
        var permitidas = new HashSet<(StatusRegistro, StatusRegistro)>
        {
            (StatusRegistro.Desejado, StatusRegistro.EmCurso),
            (StatusRegistro.Desejado, StatusRegistro.Concluido),
            (StatusRegistro.Desejado, StatusRegistro.Abandonado),
            (StatusRegistro.EmCurso, StatusRegistro.EmPausa),
            (StatusRegistro.EmCurso, StatusRegistro.Concluido),
            (StatusRegistro.EmCurso, StatusRegistro.Abandonado),
            (StatusRegistro.EmPausa, StatusRegistro.EmCurso),
            (StatusRegistro.EmPausa, StatusRegistro.Concluido),
            (StatusRegistro.EmPausa, StatusRegistro.Abandonado),
            (StatusRegistro.Abandonado, StatusRegistro.EmCurso),
            (StatusRegistro.Abandonado, StatusRegistro.Concluido),
        };

        var dados = new TheoryData<StatusRegistro, StatusRegistro, bool>();
        foreach (var de in Enum.GetValues<StatusRegistro>())
        {
            foreach (var para in Enum.GetValues<StatusRegistro>())
            {
                dados.Add(de, para, permitidas.Contains((de, para)));
            }
        }

        return dados;
    }

    [Theory]
    [MemberData(nameof(TodosOsPares))]
    public void Cada_par_de_status_e_permitido_ou_recusado_conforme_o_diagrama(StatusRegistro de, StatusRegistro para, bool permitida)
    {
        var registro = Em(de);
        var eventos = registro.Eventos.Count;
        Assert.Equal(permitida, registro.TransicoesPermitidas.Contains(para)); // o que a API anuncia é o que aceita

        var falha = registro.MudarStatus(Livro, para, null, null, Hoje, Agora);

        if (permitida)
        {
            Assert.Null(falha);
            Assert.Equal(para, registro.Status);
            Assert.Equal(eventos + 1, registro.Eventos.Count);
            Assert.Equal((de, para), (registro.Eventos[^1].De!.Value, registro.Eventos[^1].Para));
        }
        else
        {
            Assert.Equal(new FalhaRegistro.TransicaoInvalida(de, para), falha);
            Assert.Equal(de, registro.Status);
            Assert.Equal(eventos, registro.Eventos.Count);
        }
    }

    [Theory]
    [InlineData(StatusRegistro.EmPausa)]
    [InlineData(StatusRegistro.Abandonado)]
    public void So_entra_na_biblioteca_como_desejado_em_curso_ou_concluido(StatusRegistro status)
    {
        var falha = Registro.Criar(Guid.NewGuid(), Guid.NewGuid(), Livro, status, null, Hoje, Agora, out var registro);

        Assert.Equal(new FalhaRegistro.TransicaoInvalida(null, status), falha);
        Assert.Null(registro);
    }

    [Fact]
    public void Entrar_na_biblioteca_gera_o_primeiro_evento_e_o_primeiro_ciclo()
    {
        var registro = Novo(StatusRegistro.EmCurso);

        var ciclo = Assert.Single(registro.Ciclos);
        Assert.Equal(1, ciclo.Numero);
        Assert.Equal(DataAproximada.Dia(Hoje), ciclo.Inicio);
        var evento = Assert.Single(registro.Eventos);
        Assert.Null(evento.De);
        Assert.Equal(StatusRegistro.EmCurso, evento.Para);
        Assert.Equal(ciclo.Id, evento.CicloId);
    }

    // ---------- Datas ----------

    [Fact]
    public void Concluir_direto_guarda_a_data_aproximada_sem_inicio()
    {
        var registro = Novo(StatusRegistro.Concluido, new DataAproximada(new DateOnly(2019, 7, 14), PrecisaoData.Ano));

        var ciclo = registro.CicloAtual;
        Assert.Null(ciclo.Inicio);
        Assert.Equal(new DateOnly(2019, 1, 1), ciclo.Fim!.Value.Data);
        Assert.Equal(PrecisaoData.Ano, ciclo.Fim.Value.Precisao);
    }

    [Fact]
    public void Desejado_nao_tem_data()
    {
        var falha = Registro.Criar(Guid.NewGuid(), Guid.NewGuid(), Livro, StatusRegistro.Desejado, DataAproximada.Dia(Hoje), Hoje, Agora, out _);

        Assert.IsType<FalhaRegistro.DadoInvalido>(falha);
    }

    [Fact]
    public void Data_no_futuro_e_recusada()
    {
        var falha = Registro.Criar(Guid.NewGuid(), Guid.NewGuid(), Livro, StatusRegistro.EmCurso, DataAproximada.Dia(Hoje.AddDays(1)), Hoje, Agora, out _);

        Assert.Equal("data", Assert.IsType<FalhaRegistro.DadoInvalido>(falha).Campo);
    }

    [Fact]
    public void Mes_corrente_nao_e_futuro()
    {
        Assert.Null(Registro.Criar(Guid.NewGuid(), Guid.NewGuid(), Livro, StatusRegistro.Concluido,
            new DataAproximada(new DateOnly(2026, 12, 31), PrecisaoData.Mes), Hoje, Agora, out _));
    }

    [Fact]
    public void Termino_antes_do_inicio_e_recusado_mas_o_mesmo_mes_vale()
    {
        var registro = Novo(StatusRegistro.EmCurso, DataAproximada.Dia(new DateOnly(2026, 3, 20)));

        Assert.IsType<FalhaRegistro.DadoInvalido>(
            registro.MudarStatus(Livro, StatusRegistro.Concluido, DataAproximada.Dia(new DateOnly(2026, 3, 19)), null, Hoje, Agora));
        Assert.Null(
            registro.MudarStatus(Livro, StatusRegistro.Concluido, new DataAproximada(new DateOnly(2026, 3, 1), PrecisaoData.Mes), null, Hoje, Agora));
    }

    [Fact]
    public void Data_so_vale_para_comecar_ou_concluir()
    {
        var registro = Em(StatusRegistro.EmCurso);

        var falha = registro.MudarStatus(Livro, StatusRegistro.EmPausa, DataAproximada.Dia(Hoje), null, Hoje, Agora);

        Assert.Equal("data", Assert.IsType<FalhaRegistro.DadoInvalido>(falha).Campo);
    }

    // ---------- Abandono e retomada ----------

    [Fact]
    public void Abandonar_guarda_o_motivo_e_retomar_continua_no_mesmo_ciclo()
    {
        var registro = Em(StatusRegistro.EmCurso);
        var ciclo = registro.CicloAtual;

        Assert.Null(registro.MudarStatus(Livro, StatusRegistro.Abandonado, null, "  Arrastado demais  ", Hoje, Agora));
        Assert.Equal("Arrastado demais", ciclo.MotivoAbandono);

        Assert.Null(registro.MudarStatus(Livro, StatusRegistro.EmCurso, null, null, Hoje, Agora));
        Assert.Same(ciclo, registro.CicloAtual);
        Assert.Null(ciclo.MotivoAbandono);
        Assert.Single(registro.Ciclos);
    }

    [Fact]
    public void Motivo_so_vale_para_abandonar_e_tem_limite()
    {
        var registro = Em(StatusRegistro.EmCurso);

        Assert.IsType<FalhaRegistro.DadoInvalido>(registro.MudarStatus(Livro, StatusRegistro.EmPausa, null, "cansei", Hoje, Agora));
        Assert.IsType<FalhaRegistro.DadoInvalido>(
            registro.MudarStatus(Livro, StatusRegistro.Abandonado, null, new string('x', Registro.MotivoMaximo + 1), Hoje, Agora));
    }

    [Fact]
    public void Retomar_um_abandono_que_nunca_comecou_marca_o_inicio()
    {
        var registro = Em(StatusRegistro.Desejado);
        Assert.Null(registro.MudarStatus(Livro, StatusRegistro.Abandonado, null, null, Hoje, Agora));

        Assert.Null(registro.MudarStatus(Livro, StatusRegistro.EmCurso, null, null, Hoje, Agora));

        Assert.Equal(DataAproximada.Dia(Hoje), registro.CicloAtual.Inicio);
    }

    // ---------- Ler de novo ----------

    [Fact]
    public void Ler_de_novo_abre_o_segundo_ciclo_sem_perder_o_primeiro()
    {
        var registro = Novo(StatusRegistro.Concluido, new DataAproximada(new DateOnly(2019, 1, 1), PrecisaoData.Ano));
        var primeiro = registro.CicloAtual;

        Assert.Null(registro.ConsumirDeNovo(null, Hoje, Agora));

        Assert.Equal(StatusRegistro.EmCurso, registro.Status);
        Assert.Equal(2, registro.Ciclos.Count);
        Assert.Equal(2, registro.CicloAtual.Numero);
        Assert.Equal(DataAproximada.Dia(Hoje), registro.CicloAtual.Inicio);
        Assert.Equal(new DateOnly(2019, 1, 1), primeiro.Fim!.Value.Data);
        Assert.Equal((StatusRegistro.Concluido, StatusRegistro.EmCurso), (registro.Eventos[^1].De!.Value, registro.Eventos[^1].Para));
        Assert.Equal(registro.CicloAtual.Id, registro.Eventos[^1].CicloId);
    }

    [Theory]
    [InlineData(StatusRegistro.Desejado)]
    [InlineData(StatusRegistro.EmCurso)]
    [InlineData(StatusRegistro.EmPausa)]
    [InlineData(StatusRegistro.Abandonado)]
    public void Ler_de_novo_so_depois_de_concluir(StatusRegistro status)
    {
        var registro = Em(status);

        Assert.False(registro.PodeConsumirDeNovo);
        Assert.IsType<FalhaRegistro.TransicaoInvalida>(registro.ConsumirDeNovo(null, Hoje, Agora));
        Assert.Single(registro.Ciclos);
    }

    [Fact]
    public void Novo_ciclo_nao_comeca_antes_do_termino_do_anterior()
    {
        var registro = Novo(StatusRegistro.Concluido, DataAproximada.Dia(new DateOnly(2025, 6, 10)));

        var falha = registro.ConsumirDeNovo(DataAproximada.Dia(new DateOnly(2025, 6, 9)), Hoje, Agora);

        Assert.IsType<FalhaRegistro.DadoInvalido>(falha);
    }
}
