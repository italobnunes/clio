namespace Clio.Domain.Biblioteca;

/// <summary>Por que uma operação no registro foi recusada.</summary>
public abstract record FalhaRegistro
{
    /// <summary>A máquina de estados não permite ir de <paramref name="De"/> para <paramref name="Para"/>.</summary>
    public sealed record TransicaoInvalida(StatusRegistro? De, StatusRegistro Para) : FalhaRegistro;

    /// <summary>Um dado enviado não vale (campo no formato do contrato da API).</summary>
    public sealed record DadoInvalido(string Campo, string Mensagem) : FalhaRegistro;
}

/// <summary>
/// Relação de um usuário com uma obra (docs/04 §1). O status reflete o ciclo mais recente;
/// cada leitura ou assistida é um <see cref="Ciclo"/> e toda mudança gera um <see cref="EventoStatus"/>.
/// </summary>
public sealed class Registro
{
    public const int MotivoMaximo = 500;

    /// <summary>Com que status uma obra pode entrar na biblioteca.</summary>
    public static readonly IReadOnlyList<StatusRegistro> StatusIniciais =
        [StatusRegistro.Desejado, StatusRegistro.EmCurso, StatusRegistro.Concluido];

    /// <summary>
    /// Transições de docs/04 §1.3. "Ler de novo" (concluído → novo ciclo em curso) não está aqui:
    /// é <see cref="ConsumirDeNovo"/>, porque abre outro ciclo em vez de mudar o atual.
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

    private Registro() { } // EF Core

    public Guid Id { get; private set; }
    public Guid UsuarioId { get; private set; }
    public Guid ObraId { get; private set; }
    public StatusRegistro Status { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; }
    public DateTimeOffset AtualizadoEm { get; private set; }

    public IReadOnlyList<Ciclo> Ciclos => _ciclos;
    public IReadOnlyList<EventoStatus> Eventos => _eventos;

    public Ciclo CicloAtual => _ciclos.MaxBy(c => c.Numero)
        ?? throw new InvalidOperationException("Registro sem ciclo.");

    public IReadOnlyList<StatusRegistro> TransicoesPermitidas => Transicoes[Status];

    /// <summary>"Ler de novo" / "assistir de novo": só depois de concluir.</summary>
    public bool PodeConsumirDeNovo => Status == StatusRegistro.Concluido;

    /// <summary>
    /// Põe a obra na biblioteca. Em curso começa o 1º ciclo em <paramref name="data"/> (ou hoje);
    /// concluído registra um consumo passado, com data de término aproximada (ou hoje).
    /// </summary>
    public static FalhaRegistro? Criar(
        Guid usuarioId, Guid obraId, StatusRegistro status, DataAproximada? data,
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

        var ciclo = Ciclo.Novo(novo.Id, 1);
        if (status == StatusRegistro.EmCurso)
        {
            ciclo.Iniciar(data ?? DataAproximada.Dia(hoje));
        }
        else if (status == StatusRegistro.Concluido)
        {
            ciclo.Concluir(data ?? DataAproximada.Dia(hoje));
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
    public FalhaRegistro? MudarStatus(StatusRegistro para, DataAproximada? data, string? motivo, DateOnly hoje, DateTimeOffset agora)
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

                ciclo.Concluir(fim);
                break;
            case StatusRegistro.Abandonado:
                ciclo.Abandonar(motivo);
                break;
        }

        _eventos.Add(EventoStatus.Novo(Id, ciclo.Id, Status, para, agora));
        Status = para;
        AtualizadoEm = agora;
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

        var ciclo = Ciclo.Novo(Id, anterior.Numero + 1);
        ciclo.Iniciar(inicio);
        _ciclos.Add(ciclo);
        _eventos.Add(EventoStatus.Novo(Id, ciclo.Id, Status, StatusRegistro.EmCurso, agora));
        Status = StatusRegistro.EmCurso;
        AtualizadoEm = agora;
        return null;
    }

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

    public DataAproximada? Inicio =>
        InicioData is { } d && InicioPrecisao is { } p ? new DataAproximada(d, p) : null;

    public DataAproximada? Fim =>
        FimData is { } d && FimPrecisao is { } p ? new DataAproximada(d, p) : null;

    internal static Ciclo Novo(Guid registroId, int numero) => new()
    {
        Id = Guid.CreateVersion7(),
        RegistroId = registroId,
        Numero = numero,
        Origem = OrigemCiclo.Manual,
    };

    internal void Iniciar(DataAproximada data)
    {
        InicioData = data.Data;
        InicioPrecisao = data.Precisao;
    }

    internal void Retomar() => MotivoAbandono = null;

    internal void Concluir(DataAproximada data)
    {
        FimData = data.Data;
        FimPrecisao = data.Precisao;
        MotivoAbandono = null;
    }

    internal void Abandonar(string? motivo) => MotivoAbandono = motivo;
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
