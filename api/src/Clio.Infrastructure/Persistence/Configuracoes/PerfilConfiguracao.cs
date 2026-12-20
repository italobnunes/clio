using Clio.Domain.Contas;
using Clio.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clio.Infrastructure.Persistence.Configuracoes;

internal sealed class PerfilConfiguracao : IEntityTypeConfiguration<Perfil>
{
    public void Configure(EntityTypeBuilder<Perfil> builder)
    {
        builder.ToTable("perfis");
        builder.HasKey(p => p.UsuarioId);
        builder.Property(p => p.NomeExibicao).HasMaxLength(Perfil.NomeExibicaoMaximo).IsRequired();
        builder.Property(p => p.FusoHorario).HasMaxLength(64).IsRequired();

        builder.HasOne<Usuario>()
            .WithOne()
            .HasForeignKey<Perfil>(p => p.UsuarioId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
