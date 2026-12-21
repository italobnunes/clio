using Clio.Domain.Acervos;
using Clio.Domain.Estatisticas;

namespace Clio.Domain.Tests.Estatisticas;

public sealed class MetaTests
{
    [Theory]
    [InlineData(2026, true)]
    [InlineData(2027, true)]
    [InlineData(2025, false)]
    [InlineData(2028, false)]
    public void So_este_ano_e_o_proximo_aceitam_meta(int ano, bool aceita) =>
        Assert.Equal(aceita, Meta.ValidarAno(ano, 2026) is null);

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(1000, true)]
    [InlineData(1001, false)]
    public void Alvo_vai_de_1_a_1000(int alvo, bool aceita) => Assert.Equal(aceita, Meta.ValidarAlvo(alvo) is null);

    [Fact]
    public void Definir_troca_o_alvo_e_recusa_fora_do_limite()
    {
        var meta = Meta.Nova(Guid.NewGuid(), 2026, TipoObra.Livro, 24, DateTimeOffset.UnixEpoch);

        meta.Definir(30, DateTimeOffset.UnixEpoch.AddDays(1));

        Assert.Equal(30, meta.Alvo);
        Assert.Equal(DateTimeOffset.UnixEpoch.AddDays(1), meta.AtualizadaEm);
        Assert.Throws<ArgumentOutOfRangeException>(() => meta.Definir(0, DateTimeOffset.UnixEpoch));
    }
}
