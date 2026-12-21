namespace Clio.Domain.Biblioteca;

/// <summary>Status de um registro (docs/04 §1.1). O código em snake_case é o contrato da API.</summary>
public enum StatusRegistro
{
    Desejado = 1,
    EmCurso = 2,
    EmPausa = 3,
    Concluido = 4,
    Abandonado = 5,
}

/// <summary>Quanto se sabe de uma data: o dia exato, só o mês ou só o ano (docs/04 §1.3).</summary>
public enum PrecisaoData
{
    Dia = 1,
    Mes = 2,
    Ano = 3,
}

/// <summary>De onde veio o ciclo. A importação de outros apps chega na fase 2.</summary>
public enum OrigemCiclo
{
    Manual = 1,
    Importacao = 2,
}
