namespace Clio.Domain.Acervos;

/// <summary>
/// Tipos de obra suportados. A lista é aberta: novos acervos (ex.: HQ/mangá, "Frisos")
/// entram adicionando um valor aqui e uma definição em <see cref="Acervo"/>.
/// Ver docs/04-dominio-e-regras.md §10.
/// </summary>
public enum TipoObra
{
    Livro = 1,
    Filme = 2,
    Serie = 3,
}
