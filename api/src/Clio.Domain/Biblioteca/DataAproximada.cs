namespace Clio.Domain.Biblioteca;

/// <summary>
/// Data com precisão de dia, mês ou ano ("terminei em 2019"). Fica guardada no primeiro dia
/// do período, então duas datas se comparam pela precisão mais grossa das duas.
/// </summary>
public readonly record struct DataAproximada
{
    public static readonly DateOnly Minima = new(1900, 1, 1);

    public DataAproximada(DateOnly data, PrecisaoData precisao)
    {
        Precisao = precisao;
        Data = Truncar(data, precisao);
    }

    public DateOnly Data { get; }
    public PrecisaoData Precisao { get; }

    public static DataAproximada Dia(DateOnly data) => new(data, PrecisaoData.Dia);

    /// <summary>Negativo se esta data vem antes da outra, considerando o que se sabe das duas.</summary>
    public int CompararCom(DataAproximada outra)
    {
        var precisao = (PrecisaoData)Math.Max((int)Precisao, (int)outra.Precisao);
        return Truncar(Data, precisao).CompareTo(Truncar(outra.Data, precisao));
    }

    private static DateOnly Truncar(DateOnly data, PrecisaoData precisao) => precisao switch
    {
        PrecisaoData.Mes => new DateOnly(data.Year, data.Month, 1),
        PrecisaoData.Ano => new DateOnly(data.Year, 1, 1),
        _ => data,
    };
}
