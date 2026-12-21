using Clio.Domain.Acervos;
using Clio.Domain.Estatisticas;
using Clio.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clio.Infrastructure.Persistence.Configuracoes;

internal sealed class MetaConfiguracao : IEntityTypeConfiguration<Meta>
{
    public void Configure(EntityTypeBuilder<Meta> builder)
    {
        builder.ToTable("metas", t => t.HasCheckConstraint("ck_metas_alvo", $"alvo BETWEEN {Meta.AlvoMinimo} AND {Meta.AlvoMaximo}"));
        builder.HasKey(m => new { m.UsuarioId, m.Ano, m.Acervo });
        builder.Property(m => m.Acervo).HasConversion<ConversorEnumTexto<TipoObra>>().HasMaxLength(32);

        builder.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(m => m.UsuarioId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
