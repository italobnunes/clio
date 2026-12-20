using Clio.Domain.Acervos;

namespace Clio.Domain.Tests.Acervos;

public sealed class AcervoTests
{
    [Fact]
    public void Todo_tipo_de_obra_tem_um_acervo_definido()
    {
        foreach (var tipo in Enum.GetValues<TipoObra>())
        {
            var acervo = Acervo.De(tipo);
            Assert.Equal(tipo, acervo.Tipo);
            Assert.NotEmpty(acervo.ModosProgresso);
        }
    }

    [Fact]
    public void Lancamento_tem_os_tres_acervos_com_nomes_tematicos()
    {
        Assert.Equal(
            ["Rolos de Pergaminho", "Anfiteatro", "Crônicas"],
            Acervo.Todos.Select(a => a.NomeTematico));
    }
}
