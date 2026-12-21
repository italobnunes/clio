using Clio.Domain.Contas;
using Clio.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clio.Infrastructure.Persistence.Configuracoes;

internal sealed class PreferenciasConfiguracao : IEntityTypeConfiguration<Preferencias>
{
    public void Configure(EntityTypeBuilder<Preferencias> builder)
    {
        builder.ToTable("preferencias");
        builder.HasKey(p => p.UsuarioId);

        // Guardado como texto legível ("escuro", "claro", "sistema"), igual ao contrato da API.
        builder.Property(p => p.Tema)
            .HasConversion(t => t.ToString().ToLowerInvariant(), s => Enum.Parse<Tema>(s, true))
            .HasMaxLength(16)
            .IsRequired();

        builder.Property(p => p.ModoSpoiler)
            .HasConversion<ConversorEnumTexto<ModoSpoiler>>()
            .HasMaxLength(16)
            .HasDefaultValue(ModoSpoiler.AutoConcluidas)
            .HasSentinel(default(ModoSpoiler));

        builder.HasOne<Usuario>()
            .WithOne()
            .HasForeignKey<Preferencias>(p => p.UsuarioId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
