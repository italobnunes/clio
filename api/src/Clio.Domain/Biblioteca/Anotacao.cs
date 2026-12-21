using Clio.Domain.Acervos;
using Clio.Domain.Contas;

namespace Clio.Domain.Biblioteca;

public enum TipoAnotacao
{
    /// <summary>Feita no meio do caminho, ancorada num ponto (página, minuto, episódio).</summary>
    Durante = 1,

    /// <summary>A resenha do ciclo: uma só, depois de concluir.</summary>
    Final = 2,
}

/// <summary>Na fase 1, só privada. A pública chega com o perfil público (fase 3).</summary>
public enum VisibilidadeAnotacao
{
    Privada = 1,
}

/// <summary>Por que uma anotação aparece selada (docs/04 §3).</summary>
public enum SeloAnotacao
{
    /// <summary>Marcada como spoiler.</summary>
    Spoiler = 1,

    /// <summary>De um ponto à frente do progresso atual (proteção contextual).</summary>
    AFrente = 2,
}

/// <summary>Ponto da obra onde uma anotação foi feita, no modo de progresso da época.</summary>
public readonly record struct Ancora(ModoProgresso Modo, int Valor);

/// <summary>
/// Anotação de um ciclo (docs/04 §3, "Anotações"): "durante", ancorada num ponto, ou "final",
/// a resenha do ciclo. Texto em markdown básico (negrito, itálico, citação), guardado como veio.
/// </summary>
public sealed class Anotacao
{
    /// <summary>Limites de [D13]: anotação 1.000, resenha (anotação final) 5.000.</summary>
    public const int TextoMaximoDurante = 1_000;
    public const int TextoMaximoFinal = 5_000;

    private static readonly System.Globalization.CultureInfo Ptbr = System.Globalization.CultureInfo.GetCultureInfo("pt-BR");

    private Anotacao() { } // EF Core

    public Guid Id { get; private set; }
    public Guid RegistroId { get; private set; }
    public Guid CicloId { get; private set; }
    public TipoAnotacao Tipo { get; private set; }
    public string Texto { get; private set; } = "";
    public bool Spoiler { get; private set; }
    public ModoProgresso? AncoraModo { get; private set; }
    public int? AncoraValor { get; private set; }
    public VisibilidadeAnotacao Visibilidade { get; private set; } = VisibilidadeAnotacao.Privada;
    public DateTimeOffset CriadaEm { get; private set; }

    /// <summary>Quando foi editada pela última vez; a interface só mostra "editado" (D13).</summary>
    public DateTimeOffset? EditadaEm { get; private set; }

    public Ancora? Ancora => AncoraModo is { } modo && AncoraValor is { } valor ? new Ancora(modo, valor) : null;

    public static int TextoMaximo(TipoAnotacao tipo) => tipo == TipoAnotacao.Final ? TextoMaximoFinal : TextoMaximoDurante;

    /// <summary>
    /// Anotação no ciclo atual. "Durante" sem âncora fica no ponto em que a pessoa está; "final"
    /// só depois de concluir, e uma por ciclo.
    /// </summary>
    public static FalhaRegistro? Criar(
        Registro registro, ObraProgresso obra, IReadOnlyCollection<Anotacao> doCiclo,
        TipoAnotacao tipo, string? texto, bool spoiler, Ancora? ancora, DateTimeOffset agora, out Anotacao? anotacao)
    {
        anotacao = null;
        if (!Enum.IsDefined(tipo))
        {
            return new FalhaRegistro.DadoInvalido("tipo", "Tipo de anotação desconhecido.");
        }

        var ciclo = registro.CicloAtual;
        if (tipo == TipoAnotacao.Final)
        {
            if (registro.Status != StatusRegistro.Concluido)
            {
                return new FalhaRegistro.DadoInvalido("tipo", "A anotação final é escrita depois de concluir.");
            }

            if (doCiclo.Any(a => a.Tipo == TipoAnotacao.Final))
            {
                return new FalhaRegistro.DadoInvalido("tipo", "Este ciclo já tem uma anotação final. Edite a que existe.");
            }

            if (ancora is not null)
            {
                return new FalhaRegistro.DadoInvalido("ancora", "A anotação final não tem âncora.");
            }
        }

        if (ValidarTexto(texto, tipo) is { } falhaTexto)
        {
            return falhaTexto;
        }

        Ancora? ponto = null;
        if (tipo == TipoAnotacao.Durante)
        {
            ponto = ancora ?? new Ancora(ciclo.ModoProgresso, ciclo.ProgressoAtual);
            if (ValidarAncora(ponto.Value, obra, ciclo) is { } falhaAncora)
            {
                return falhaAncora;
            }
        }

        anotacao = new Anotacao
        {
            Id = Guid.CreateVersion7(),
            RegistroId = registro.Id,
            CicloId = ciclo.Id,
            Tipo = tipo,
            Texto = texto!.Trim(),
            Spoiler = spoiler,
            AncoraModo = ponto?.Modo,
            AncoraValor = ponto?.Valor,
            CriadaEm = agora,
        };
        return null;
    }

    /// <summary>Muda texto, marca de spoiler ou âncora. O que vier nulo fica como está.</summary>
    public FalhaRegistro? Editar(string? texto, bool? spoiler, Ancora? ancora, ObraProgresso obra, Ciclo ciclo, DateTimeOffset agora)
    {
        if (texto is not null && ValidarTexto(texto, Tipo) is { } falhaTexto)
        {
            return falhaTexto;
        }

        if (ancora is { } ponto)
        {
            if (Tipo == TipoAnotacao.Final)
            {
                return new FalhaRegistro.DadoInvalido("ancora", "A anotação final não tem âncora.");
            }

            if (ValidarAncora(ponto, obra, ciclo) is { } falhaAncora)
            {
                return falhaAncora;
            }
        }

        var novoTexto = texto?.Trim() ?? Texto;
        var novoSpoiler = spoiler ?? Spoiler;
        var novaAncora = ancora ?? Ancora;
        if (novoTexto == Texto && novoSpoiler == Spoiler && novaAncora == Ancora)
        {
            return null; // nada mudou: não marca como editada
        }

        Texto = novoTexto;
        Spoiler = novoSpoiler;
        AncoraModo = novaAncora?.Modo;
        AncoraValor = novaAncora?.Valor;
        EditadaEm = agora;
        return null;
    }

    /// <summary>
    /// Se a anotação aparece selada para quem lê, com o modo de spoiler dela (docs/04 §3).
    /// Em <c>auto_concluidas</c>, nada fica selado numa obra concluída. Fora disso, sela o que está
    /// marcado como spoiler e o que está à frente do ponto atual (no ciclo atual, como numa releitura).
    /// <c>nunca_ocultar</c> desliga as duas coisas.
    /// </summary>
    public SeloAnotacao? SeloPara(Registro registro, ObraProgresso obra, ModoSpoiler modo)
    {
        if (modo == ModoSpoiler.NuncaOcultar)
        {
            return null;
        }

        if (modo == ModoSpoiler.AutoConcluidas && registro.Status == StatusRegistro.Concluido)
        {
            return null;
        }

        if (Spoiler)
        {
            return SeloAnotacao.Spoiler;
        }

        return EstaAFrente(registro, obra) ? SeloAnotacao.AFrente : null;
    }

    /// <summary>
    /// A âncora passa do ponto atual? A anotação final vale como "no fim da obra". Âncoras em
    /// unidades que não se convertem (páginas contra minutos) não são comparadas.
    /// </summary>
    private bool EstaAFrente(Registro registro, ObraProgresso obra)
    {
        var ciclo = registro.CicloAtual;
        var atual = Registro.Normalizado(obra, ciclo.ModoProgresso, ciclo.ProgressoAtual, ciclo.TotalPersonalizado);
        if (Tipo == TipoAnotacao.Final)
        {
            // Resenha de um ciclo anterior, numa releitura que ainda não chegou ao fim.
            return CicloId != ciclo.Id && registro.Status != StatusRegistro.Concluido;
        }

        if (Ancora is not { } ancora)
        {
            return false;
        }

        var ponto = Registro.Normalizado(obra, ancora.Modo, ancora.Valor, ciclo.TotalPersonalizado);
        return ponto.Unidade == atual.Unidade && ponto.Valor is { } p && atual.Valor is { } a && p > a;
    }

    private static FalhaRegistro.DadoInvalido? ValidarTexto(string? texto, TipoAnotacao tipo)
    {
        var limpo = texto?.Trim() ?? "";
        if (limpo.Length == 0)
        {
            return new("texto", "Escreva alguma coisa.");
        }

        var maximo = TextoMaximo(tipo);
        return limpo.Length > maximo ? new("texto", $"Use até {maximo.ToString("N0", Ptbr)} caracteres.") : null;
    }

    private static FalhaRegistro.DadoInvalido? ValidarAncora(Ancora ancora, ObraProgresso obra, Ciclo ciclo)
    {
        if (!obra.ModosDisponiveis.Contains(ancora.Modo))
        {
            return new("ancora", "Este acervo não usa esse modo de progresso.");
        }

        var total = obra.Total(ancora.Modo, ciclo.TotalPersonalizado) ?? ObraProgresso.ValorMaximo;
        return ancora.Valor < 0 || ancora.Valor > total ? new("ancora", $"Use um ponto entre 0 e {total}.") : null;
    }
}
