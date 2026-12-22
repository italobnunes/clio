using Clio.Domain.Acervos;

namespace Clio.Domain.Biblioteca;

/// <summary>Por que uma operação no registro foi recusada.</summary>
public abstract record FalhaRegistro
{
    /// <summary>A máquina de estados não permite ir de <paramref name="De"/> para <paramref name="Para"/>.</summary>
    public sealed record TransicaoInvalida(StatusRegistro? De, StatusRegistro Para) : FalhaRegistro;

    /// <summary>Um dado enviado não vale (campo no formato do contrato da API).</summary>
    public sealed record DadoInvalido(string Campo, string Mensagem) : FalhaRegistro;

    /// <summary>
    /// Uma atualização feita offline chegou depois de o registro mudar em outro lugar: aplicá-la
    /// desfaria a mudança mais nova (docs/04 §2, fila offline da 1.14).
    /// </summary>
    public sealed record Desatualizado(DateTimeOffset AtualizadoEm) : FalhaRegistro;
}

/// <summary>
/// Relação de um usuário com uma obra (docs/04 §1). O status reflete o ciclo mais recente;
/// cada leitura ou assistida é um <see cref="Ciclo"/>, toda mudança gera um <see cref="EventoStatus"/>
/// e toda atualização de progresso um <see cref="HistoricoProgresso"/>.
/// </summary>
public sealed class Registro
{
    public const int MotivoMaximo = 500;

    /// <summary>Estrelas de 0,5 a 5, em passos de 0,5 (docs/04 §5).</summary>
    public const decimal NotaMinima = 0.5m;
    public const decimal NotaMaxima = 5m;

    /// <summary>Com que status uma obra pode entrar na biblioteca.</summary>
    public static readonly IReadOnlyList<StatusRegistro> StatusIniciais =
        [StatusRegistro.Desejado, StatusRegistro.EmCurso, StatusRegistro.Concluido];

    /// <summary>
    /// Transições de docs/04 §1.3. "Ler de novo" (concluído → novo ciclo em curso) não está aqui:
    /// é <see cref="ConsumirDeNovo"/>, porque abre outro ciclo em vez de mudar o atual. A reabertura
    /// de uma série "em dia" com novidade também não: acontece ao atualizar o progresso (D4).
    /// </summary>
    private static readonly Dictionary<StatusRegistro, StatusRegistro[]> Transicoes = new()
    {
        [StatusRegistro.Desejado] = [StatusRegistro.EmCurso, StatusRegistro.Concluido, StatusRegistro.Abandonado],
        [StatusRegistro.EmCurso] = [StatusRegistro.EmPausa, StatusRegistro.Concluido, StatusRegistro.Abandonado],
        [StatusRegistro.EmPausa] = [StatusRegistro.EmCurso, StatusRegistro.Concluido, StatusRegistro.Abandonado],
        [StatusRegistro.Abandonado] = [StatusRegistro.EmCurso, StatusRegistro.Concluido],
        [StatusRegistro.Concluido] = [],
    };

    private readonly List<Ciclo> _ciclos = [];
    private readonly List<EventoStatus> _eventos = [];
    private readonly List<HistoricoProgresso> _progresso = [];

    private Registro() { } // EF Core

    public Guid Id { get; private set; }
    public Guid UsuarioId { get; private set; }
    public Guid ObraId { get; private set; }
    public StatusRegistro Status { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; }
    public DateTimeOffset AtualizadoEm { get; private set; }

    /// <summary>Opinião atual sobre a obra; opcional (docs/04 §5). Nota por ciclo fica para depois [D6].</summary>
    public decimal? Nota { get; private set; }

    /// <summary>Favoritada com a lucerna (D7).</summary>
    public bool Favorito { get; private set; }

    /// <summary>Selo pessoal "Aclamado pelo Clarim de Clio": nota 5 (docs/04 §5, corrige E10).</summary>
    public bool Aclamado => Nota == NotaMaxima;

    public IReadOnlyList<Ciclo> Ciclos => _ciclos;
    public IReadOnlyList<EventoStatus> Eventos => _eventos;
    public IReadOnlyList<HistoricoProgresso> Progresso => _progresso;

    public Ciclo CicloAtual => _ciclos.MaxBy(c => c.Numero)
        ?? throw new InvalidOperationException("Registro sem ciclo.");

    public IReadOnlyList<StatusRegistro> TransicoesPermitidas => Transicoes[Status];

    /// <summary>"Ler de novo" / "assistir de novo": só depois de concluir.</summary>
    public bool PodeConsumirDeNovo => Status == StatusRegistro.Concluido;

    /// <summary>
    /// Série em andamento vista até o último episódio lançado (D4): concluída, com a marca "em dia".
    /// A marca some quando a série é finalizada.
    /// </summary>
    public bool EstaEmDia(ObraProgresso obra) =>
        Status == StatusRegistro.Concluido && CicloAtual.EmDiaDesde is not null && obra.EmAndamento;

    /// <summary>Em dia, mas já saiu episódio depois do que foi visto: dá para reabrir no mesmo ciclo.</summary>
    public bool TemNovidade(ObraProgresso obra) =>
        EstaEmDia(obra) && obra.TotalEpisodios > CicloAtual.ProgressoAtual;

    /// <summary>
    /// Dá para atualizar o progresso fora de um ciclo concluído (ou de uma série em dia com novidade).
    /// Obras sem total conhecido de episódios não têm progresso por episódio.
    /// </summary>
    public bool PodeAtualizarProgresso(ObraProgresso obra) =>
        (Status != StatusRegistro.Concluido || TemNovidade(obra))
        && !(CicloAtual.ModoProgresso == ModoProgresso.Episodios && obra.TotalEpisodios == 0);

    /// <summary>
    /// Põe a obra na biblioteca. Em curso começa o 1º ciclo em <paramref name="data"/> (ou hoje);
    /// concluído registra um consumo passado, com data de término aproximada (ou hoje).
    /// </summary>
    public static FalhaRegistro? Criar(
        Guid usuarioId, Guid obraId, ObraProgresso obra, StatusRegistro status, DataAproximada? data,
        DateOnly hoje, DateTimeOffset agora, out Registro? registro)
    {
        registro = null;
        if (!StatusIniciais.Contains(status))
        {
            return new FalhaRegistro.TransicaoInvalida(null, status);
        }

        if (status == StatusRegistro.Desejado && data is not null)
        {
            return new FalhaRegistro.DadoInvalido("data", "Uma obra desejada ainda não tem data.");
        }

        if (ValidarData(data, hoje) is { } falhaData)
        {
            return falhaData;
        }

        var novo = new Registro
        {
            Id = Guid.CreateVersion7(),
            UsuarioId = usuarioId,
            ObraId = obraId,
            Status = status,
            CriadoEm = agora,
            AtualizadoEm = agora,
        };

        var ciclo = Ciclo.Novo(novo.Id, 1, obra.ModoPadrao, null);
        if (status == StatusRegistro.EmCurso)
        {
            ciclo.Iniciar(data ?? DataAproximada.Dia(hoje));
        }
        else if (status == StatusRegistro.Concluido)
        {
            ciclo.Concluir(data ?? DataAproximada.Dia(hoje), obra);
        }

        novo._ciclos.Add(ciclo);
        novo._eventos.Add(EventoStatus.Novo(novo.Id, ciclo.Id, null, status, agora));
        registro = novo;
        return null;
    }

    /// <summary>
    /// Muda o status do ciclo atual. <paramref name="data"/> vale para começar (início) e concluir
    /// (término); <paramref name="motivo"/> só para abandonar. Retomar um abandono mantém o ciclo.
    /// </summary>
    public FalhaRegistro? MudarStatus(
        ObraProgresso obra, StatusRegistro para, DataAproximada? data, string? motivo, DateOnly hoje, DateTimeOffset agora)
    {
        if (!Transicoes[Status].Contains(para))
        {
            return new FalhaRegistro.TransicaoInvalida(Status, para);
        }

        var ciclo = CicloAtual;
        // Começar de fato: de desejado, ou retomando um abandono que nunca chegou a começar.
        var comecando = para == StatusRegistro.EmCurso && ciclo.Inicio is null;
        if (data is not null && !comecando && para != StatusRegistro.Concluido)
        {
            return new FalhaRegistro.DadoInvalido("data", "A data só vale para começar ou concluir.");
        }

        motivo = Texto.Limpar(motivo);
        if (motivo is not null && para != StatusRegistro.Abandonado)
        {
            return new FalhaRegistro.DadoInvalido("motivo", "O motivo só vale para abandonar.");
        }

        if (motivo?.Length > MotivoMaximo)
        {
            return new FalhaRegistro.DadoInvalido("motivo", $"O motivo pode ter até {MotivoMaximo} caracteres.");
        }

        if (ValidarData(data, hoje) is { } falhaData)
        {
            return falhaData;
        }

        switch (para)
        {
            case StatusRegistro.EmCurso when comecando:
                ciclo.Iniciar(data ?? DataAproximada.Dia(hoje));
                ciclo.Retomar();
                break;
            case StatusRegistro.EmCurso: // retomar (de pausa ou de abandono): mesmo ciclo
                ciclo.Retomar();
                break;
            case StatusRegistro.Concluido:
                var fim = data ?? DataAproximada.Dia(hoje);
                if (ciclo.Inicio is { } inicio && fim.CompararCom(inicio) < 0)
                {
                    return new FalhaRegistro.DadoInvalido("data", "O término não pode vir antes do início.");
                }

                ciclo.Concluir(fim, obra);
                break;
            case StatusRegistro.Abandonado:
                ciclo.Abandonar(motivo);
                break;
        }

        Mudar(ciclo, para, agora);
        return null;
    }

    /// <summary>Ler ou assistir de novo: abre um novo ciclo em curso, sem mexer nos anteriores.</summary>
    public FalhaRegistro? ConsumirDeNovo(DataAproximada? data, DateOnly hoje, DateTimeOffset agora)
    {
        if (!PodeConsumirDeNovo)
        {
            return new FalhaRegistro.TransicaoInvalida(Status, StatusRegistro.EmCurso);
        }

        if (ValidarData(data, hoje) is { } falhaData)
        {
            return falhaData;
        }

        var inicio = data ?? DataAproximada.Dia(hoje);
        var anterior = CicloAtual;
        if (anterior.Fim is { } fimAnterior && inicio.CompararCom(fimAnterior) < 0)
        {
            return new FalhaRegistro.DadoInvalido("data", "O novo ciclo não pode começar antes do término do anterior.");
        }

        // A releitura costuma ser na mesma edição e no mesmo formato.
        var ciclo = Ciclo.Novo(Id, anterior.Numero + 1, anterior.ModoProgresso, anterior.TotalPersonalizado);
        ciclo.Iniciar(inicio);
        _ciclos.Add(ciclo);
        Mudar(ciclo, StatusRegistro.EmCurso, agora);
        return null;
    }

    /// <summary>
    /// Nova posição no ciclo atual (docs/04 §2), na unidade de <paramref name="modo"/> (ou do modo atual).
    /// Livros podem ajustar o total de páginas da edição. Atualizar algo desejado, pausado ou
    /// abandonado o põe em curso; numa série em dia com novidade, reabre o mesmo ciclo (D4).
    /// </summary>
    public FalhaRegistro? AtualizarProgresso(
        ObraProgresso obra, int valor, ModoProgresso? modo, int? totalPaginas, DateOnly hoje, DateTimeOffset agora)
    {
        var ciclo = CicloAtual;
        if (Status == StatusRegistro.Concluido && !TemNovidade(obra))
        {
            return new FalhaRegistro.TransicaoInvalida(Status, StatusRegistro.EmCurso);
        }

        var novoModo = modo ?? ciclo.ModoProgresso;
        if (!obra.ModosDisponiveis.Contains(novoModo))
        {
            return new FalhaRegistro.DadoInvalido("modo", "Esse modo de progresso não vale para este acervo.");
        }

        if (totalPaginas is not null)
        {
            if (obra.Tipo != TipoObra.Livro)
            {
                return new FalhaRegistro.DadoInvalido("totalPaginas", "Só livros têm total de páginas.");
            }

            if (totalPaginas is < 1 or > ObraProgresso.ValorMaximo)
            {
                return new FalhaRegistro.DadoInvalido("totalPaginas", $"O total de páginas vai de 1 a {ObraProgresso.ValorMaximo}.");
            }
        }

        var totalEdicao = totalPaginas ?? ciclo.TotalPersonalizado;
        var total = obra.Total(novoModo, totalEdicao);
        if (novoModo == ModoProgresso.Episodios && total is 0)
        {
            return new FalhaRegistro.DadoInvalido("valor", "Cadastre as temporadas da série para acompanhar os episódios.");
        }

        if (valor < 0 || valor > (total ?? ObraProgresso.ValorMaximo))
        {
            return new FalhaRegistro.DadoInvalido("valor", $"O progresso vai de 0 a {total ?? ObraProgresso.ValorMaximo}.");
        }

        if (Status == StatusRegistro.Concluido && valor <= ciclo.ProgressoAtual)
        {
            // Em dia com novidade: só reabre andando para frente.
            return new FalhaRegistro.TransicaoInvalida(Status, StatusRegistro.EmCurso);
        }

        var antes = Normalizado(obra, ciclo.ModoProgresso, ciclo.ProgressoAtual, ciclo.TotalPersonalizado);
        var mudou = valor != ciclo.ProgressoAtual || novoModo != ciclo.ModoProgresso;
        ciclo.DefinirProgresso(novoModo, valor, totalEdicao);
        var depois = Normalizado(obra, novoModo, valor, totalEdicao);

        if (mudou)
        {
            var delta = antes.Unidade == depois.Unidade && antes.Valor is { } a && depois.Valor is { } d ? d - a : (int?)null;
            _progresso.Add(HistoricoProgresso.Novo(Id, ciclo.Id, agora, novoModo, valor, delta));
        }

        if (Status != StatusRegistro.EmCurso)
        {
            if (ciclo.Inicio is null)
            {
                ciclo.Iniciar(DataAproximada.Dia(hoje));
            }

            if (Status == StatusRegistro.Concluido)
            {
                ciclo.Reabrir(); // novidade numa série em dia: o mesmo ciclo volta a correr
            }

            ciclo.Retomar();
            Mudar(ciclo, StatusRegistro.EmCurso, agora);
        }

        AtualizadoEm = agora;
        return null;
    }

    /// <summary>Dá ou tira a nota. Uma obra só desejada ainda não tem o que avaliar.</summary>
    public FalhaRegistro? Avaliar(decimal? nota, DateTimeOffset agora)
    {
        if (nota is { } n)
        {
            if (Status == StatusRegistro.Desejado)
            {
                return new FalhaRegistro.DadoInvalido("nota", "Avalie depois de começar.");
            }

            if (n < NotaMinima || n > NotaMaxima || n * 2 != decimal.Truncate(n * 2))
            {
                return new FalhaRegistro.DadoInvalido("nota", "A nota vai de 0,5 a 5, em meias estrelas.");
            }
        }

        if (Nota != nota)
        {
            Nota = nota;
            AtualizadoEm = agora;
        }

        return null;
    }

    public void Favoritar(bool favorito, DateTimeOffset agora)
    {
        if (Favorito != favorito)
        {
            Favorito = favorito;
            AtualizadoEm = agora;
        }
    }

    /// <summary>
    /// Onde o ciclo atual foi lido ou assistido (docs/04 §1.4). Os nomes chegam já resolvidos contra
    /// as tags padrão e as da pessoa; aqui se valida quantidade e tamanho.
    /// </summary>
    public FalhaRegistro? DefinirOndeConsumiu(IReadOnlyList<string> tags, DateTimeOffset agora)
    {
        if (Status == StatusRegistro.Desejado)
        {
            return new FalhaRegistro.DadoInvalido("tags", "Diga onde consumiu depois de começar.");
        }

        if (OndeConsumiu.Normalizar(tags) is not { } limpas)
        {
            return new FalhaRegistro.DadoInvalido(
                "tags", $"Use até {OndeConsumiu.MaximoPorCiclo} lugares, cada um com até {OndeConsumiu.NomeMaximo} caracteres.");
        }

        if (!CicloAtual.OndeConsumiu.SequenceEqual(limpas))
        {
            CicloAtual.DefinirOndeConsumiu(limpas);
            AtualizadoEm = agora;
        }

        return null;
    }

    /// <summary>Confirma ou corrige quando o ciclo atual, já concluído, terminou (passo 3 do ritual).</summary>
    public FalhaRegistro? CorrigirTermino(DataAproximada data, DateOnly hoje, DateTimeOffset agora)
    {
        if (Status != StatusRegistro.Concluido)
        {
            return new FalhaRegistro.DadoInvalido("data", "Só dá para corrigir o término de um ciclo concluído.");
        }

        if (ValidarData(data, hoje) is { } falha)
        {
            return falha;
        }

        var ciclo = CicloAtual;
        if (ciclo.Inicio is { } inicio && data.CompararCom(inicio) < 0)
        {
            return new FalhaRegistro.DadoInvalido("data", "O término não pode vir antes do início.");
        }

        var anterior = _ciclos.Where(c => c.Numero < ciclo.Numero).MaxBy(c => c.Numero);
        if (anterior?.Fim is { } fimAnterior && data.CompararCom(fimAnterior) < 0)
        {
            return new FalhaRegistro.DadoInvalido("data", "O término não pode vir antes do fim do ciclo anterior.");
        }

        ciclo.CorrigirFim(data);
        AtualizadoEm = agora;
        return null;
    }

    private void Mudar(Ciclo ciclo, StatusRegistro para, DateTimeOffset agora)
    {
        _eventos.Add(EventoStatus.Novo(Id, ciclo.Id, Status, para, agora));
        Status = para;
        AtualizadoEm = agora;
    }

    /// <summary>Progresso na unidade comum do acervo: páginas (também via %), minutos ou episódios.</summary>
    internal static (string Unidade, int? Valor) Normalizado(ObraProgresso obra, ModoProgresso modo, int valor, int? totalEdicao) => modo switch
    {
        ModoProgresso.Paginas => ("paginas", valor),
        ModoProgresso.Percentual => ("paginas", obra.Total(ModoProgresso.Paginas, totalEdicao) is { } paginas
            ? (int)Math.Round(valor * paginas / 100m, MidpointRounding.AwayFromZero)
            : null),
        ModoProgresso.Minutos => ("minutos", valor),
        _ => ("episodios", valor),
    };

    private static FalhaRegistro.DadoInvalido? ValidarData(DataAproximada? data, DateOnly hoje)
    {
        if (data is not { } d)
        {
            return null;
        }

        if (d.Data < DataAproximada.Minima)
        {
            return new FalhaRegistro.DadoInvalido("data", "A data precisa ser de 1900 em diante.");
        }

        return d.CompararCom(DataAproximada.Dia(hoje)) > 0
            ? new FalhaRegistro.DadoInvalido("data", "A data não pode estar no futuro.")
            : null;
    }
}

/// <summary>
/// Uma leitura ou assistida (docs/04 §1.2). Ciclos anteriores ao atual estão sempre concluídos:
/// só se abre um novo depois de concluir.
/// </summary>
public sealed class Ciclo
{
    private Ciclo() { } // EF Core

    public Guid Id { get; private set; }
    public Guid RegistroId { get; private set; }

    /// <summary>1ª, 2ª leitura…</summary>
    public int Numero { get; private set; }

    public DateOnly? InicioData { get; private set; }
    public PrecisaoData? InicioPrecisao { get; private set; }
    public DateOnly? FimData { get; private set; }
    public PrecisaoData? FimPrecisao { get; private set; }

    /// <summary>"Por que parei", do abandono mais recente. Some ao retomar.</summary>
    public string? MotivoAbandono { get; private set; }

    public OrigemCiclo Origem { get; private set; }

    public ModoProgresso ModoProgresso { get; private set; }

    /// <summary>Posição atual na unidade do modo (página, %, minuto ou episódio de número absoluto).</summary>
    public int ProgressoAtual { get; private set; }

    /// <summary>Livros: páginas da edição deste ciclo, quando diferem da obra (L13).</summary>
    public int? TotalPersonalizado { get; private set; }

    /// <summary>
    /// Séries em andamento: quando ficou em dia pela última vez (D4). Fica guardado ao reabrir por
    /// novidade, porque as estatísticas contam a última vez que ficou em dia.
    /// </summary>
    public DateOnly? EmDiaDesde { get; private set; }

    /// <summary>Onde foi lido ou assistido (tags padrão do acervo ou da pessoa), na ordem escolhida.</summary>
    public List<string> OndeConsumiu { get; private set; } = [];

    public DataAproximada? Inicio =>
        InicioData is { } d && InicioPrecisao is { } p ? new DataAproximada(d, p) : null;

    public DataAproximada? Fim =>
        FimData is { } d && FimPrecisao is { } p ? new DataAproximada(d, p) : null;

    /// <summary>
    /// Quando o ciclo conta como concluído (Pergaminho do Tempo, metas): o término; numa série
    /// reaberta por novidade, a última vez que ficou em dia (D4). Nulo se não conta.
    /// </summary>
    public DateOnly? ConcluidoEm => FimData ?? EmDiaDesde;

    internal static Ciclo Novo(Guid registroId, int numero, ModoProgresso modo, int? totalPersonalizado) => new()
    {
        Id = Guid.CreateVersion7(),
        RegistroId = registroId,
        Numero = numero,
        Origem = OrigemCiclo.Manual,
        ModoProgresso = modo,
        TotalPersonalizado = totalPersonalizado,
    };

    internal void Iniciar(DataAproximada data)
    {
        InicioData = data.Data;
        InicioPrecisao = data.Precisao;
    }

    internal void Retomar() => MotivoAbandono = null;

    /// <summary>
    /// Concluir uma série que ainda está saindo é ficar em dia: a posição vai para o último episódio
    /// lançado (sem entrada de histórico, porque a data pode ser antiga).
    /// </summary>
    internal void Concluir(DataAproximada data, ObraProgresso obra)
    {
        FimData = data.Data;
        FimPrecisao = data.Precisao;
        MotivoAbandono = null;
        if (obra.EmAndamento && ModoProgresso == ModoProgresso.Episodios && obra.TotalEpisodios > 0)
        {
            EmDiaDesde = data.Data;
            ProgressoAtual = obra.TotalEpisodios;
        }
    }

    /// <summary>Corrige o término; se o ciclo ficou em dia ao concluir, a data do "em dia" acompanha.</summary>
    internal void CorrigirFim(DataAproximada data)
    {
        if (EmDiaDesde is not null && EmDiaDesde == FimData)
        {
            EmDiaDesde = data.Data;
        }

        FimData = data.Data;
        FimPrecisao = data.Precisao;
    }

    internal void DefinirOndeConsumiu(List<string> tags) => OndeConsumiu = tags;

    internal void Abandonar(string? motivo) => MotivoAbandono = motivo;

    internal void Reabrir()
    {
        FimData = null;
        FimPrecisao = null;
    }

    internal void DefinirProgresso(ModoProgresso modo, int valor, int? totalPersonalizado)
    {
        ModoProgresso = modo;
        ProgressoAtual = valor;
        TotalPersonalizado = totalPersonalizado;
    }
}

/// <summary>Uma mudança de status, com data (L15). <see cref="De"/> é nulo na entrada na biblioteca.</summary>
public sealed class EventoStatus
{
    private EventoStatus() { } // EF Core

    public Guid Id { get; private set; }
    public Guid RegistroId { get; private set; }
    public Guid CicloId { get; private set; }
    public StatusRegistro? De { get; private set; }
    public StatusRegistro Para { get; private set; }
    public DateTimeOffset Em { get; private set; }

    internal static EventoStatus Novo(Guid registroId, Guid cicloId, StatusRegistro? de, StatusRegistro para, DateTimeOffset em) => new()
    {
        Id = Guid.CreateVersion7(),
        RegistroId = registroId,
        CicloId = cicloId,
        De = de,
        Para = para,
        Em = em,
    };
}
