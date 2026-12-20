namespace Clio.Domain.Tests;

public sealed class TextoTests
{
    [Theory]
    [InlineData("O Senhor dos Anéis: A Sociedade do Anel", "o senhor dos aneis a sociedade do anel")]
    [InlineData("  Dom   Casmurro  ", "dom casmurro")]
    [InlineData("Amélie Poulain!", "amelie poulain")]
    [InlineData("2001: Uma Odisseia no Espaço", "2001 uma odisseia no espaco")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Normalizar_remove_acentos_pontuacao_e_espacos(string? entrada, string esperado)
    {
        Assert.Equal(esperado, Texto.Normalizar(entrada));
    }

    [Theory]
    [InlineData("  Ilíada  ", "Ilíada")]
    [InlineData("A   Odisseia", "A Odisseia")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void Limpar_colapsa_espacos_e_vazio_vira_null(string? entrada, string? esperado)
    {
        Assert.Equal(esperado, Texto.Limpar(entrada));
    }
}
