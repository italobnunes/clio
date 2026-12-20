namespace Clio.Domain.Acervos;

/// <summary>
/// Papel de uma pessoa numa obra (docs/07, obra_pessoa). Lista aberta: cada acervo
/// declara em <see cref="Acervo.PapeisCredito"/> quais papéis fazem sentido para ele.
/// </summary>
public enum PapelCredito
{
    Autor = 1,
    Tradutor = 2,
    Ilustrador = 3,
    Diretor = 4,
    Roteirista = 5,
    Criador = 6,
    Elenco = 7,
}
