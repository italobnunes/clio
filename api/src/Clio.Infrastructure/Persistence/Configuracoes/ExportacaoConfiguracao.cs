using Clio.Infrastructure.Contas;
using Clio.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clio.Infrastructure.Persistence.Configuracoes;

internal sealed class ExportacaoConfiguracao : IEntityTypeConfiguration<Exportacao>
{
    public void Configure(EntityTypeBuilder<Exportacao> builder)
    {
        builder.ToTable("exportacoes");
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => new { e.UsuarioId, e.PedidaEm });
        builder.HasIndex(e => e.ExpiraEm);
        builder.Ignore(e => e.Pronta);

        builder.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(e => e.UsuarioId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
