using Clio.Domain.Acervos;
using Clio.Domain.Contas;
using Clio.Domain.Imagens;
using Clio.Domain.Obras;

namespace Clio.Domain.Tests.Imagens;

public sealed class ImagemTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("image/jpeg", 1000)]
    [InlineData("image/png", RegrasImagem.TamanhoMaximo)]
    [InlineData("IMAGE/WEBP", 1)]
    public void Pedido_valido(string tipo, long tamanho) => Assert.Null(RegrasImagem.ValidarPedido(tipo, tamanho));

    [Theory]
    [InlineData(null, 1000)]
    [InlineData("image/gif", 1000)]
    [InlineData("application/pdf", 1000)]
    [InlineData("image/jpeg", 0)]
    [InlineData("image/jpeg", RegrasImagem.TamanhoMaximo + 1)]
    public void Pedido_invalido(string? tipo, long tamanho) => Assert.NotNull(RegrasImagem.ValidarPedido(tipo, tamanho));

    [Fact]
    public void Capa_e_2_por_3_e_avatar_e_quadrado()
    {
        Assert.Equal([160, 320, 640], RegrasImagem.Larguras(FinalidadeImagem.Capa));
        Assert.Equal(480, RegrasImagem.Altura(FinalidadeImagem.Capa, 320));
        Assert.Equal(128, RegrasImagem.Altura(FinalidadeImagem.Avatar, 128));
    }

    [Fact]
    public void So_quem_cadastrou_troca_a_capa_enquanto_pendente()
    {
        var autor = Guid.NewGuid();
        var obra = Obra.CriarManual(new NovaObra(TipoObra.Livro, "Odisseia"), [], [], autor, Agora);

        Assert.True(obra.PodeEditarCapa(autor));
        Assert.False(obra.PodeEditarCapa(Guid.NewGuid()));

        var primeira = Guid.NewGuid();
        Assert.Null(obra.DefinirCapa(primeira));
        Assert.Equal(primeira, obra.DefinirCapa(null));
        Assert.Null(obra.CapaVersao);
    }

    [Fact]
    public void Trocar_avatar_devolve_a_versao_anterior()
    {
        var perfil = Perfil.Criar(Guid.NewGuid(), "Hipátia", Agora);
        var v1 = Guid.NewGuid();

        Assert.Null(perfil.DefinirAvatar(v1));
        Assert.Equal(v1, perfil.DefinirAvatar(Guid.NewGuid()));
    }
}
