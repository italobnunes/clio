using Clio.Infrastructure.Autenticacao;
using Clio.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clio.Infrastructure.Persistence.Configuracoes;

internal sealed class SessaoRefreshConfiguracao : IEntityTypeConfiguration<SessaoRefresh>
{
    public void Configure(EntityTypeBuilder<SessaoRefresh> builder)
    {
        builder.ToTable("sessoes_refresh");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.TokenHash).HasMaxLength(64).IsRequired();
        builder.HasIndex(s => s.TokenHash).IsUnique();
        builder.HasIndex(s => s.FamiliaId);
        builder.HasIndex(s => s.UsuarioId);
        builder.Property(s => s.UserAgent).HasMaxLength(256);

        builder.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(s => s.UsuarioId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
