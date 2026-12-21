using Clio.Domain.Acervos;
using Clio.Domain.Biblioteca;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clio.Infrastructure.Persistence.Configuracoes;

internal sealed class AnotacaoConfiguracao : IEntityTypeConfiguration<Anotacao>
{
    public void Configure(EntityTypeBuilder<Anotacao> builder)
    {
        builder.ToTable("anotacoes");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Tipo).HasConversion<ConversorEnumTexto<TipoAnotacao>>().HasMaxLength(16);
        builder.Property(a => a.Texto).HasMaxLength(Anotacao.TextoMaximoFinal).IsRequired();
        builder.Property(a => a.AncoraModo).HasConversion<ConversorEnumTexto<ModoProgresso>>().HasMaxLength(16);
        builder.Property(a => a.Visibilidade).HasConversion<ConversorEnumTexto<VisibilidadeAnotacao>>().HasMaxLength(16);
        builder.Ignore(a => a.Ancora);

        // Linha do tempo da página da obra: todas as anotações do registro.
        builder.HasIndex(a => new { a.RegistroId, a.CriadaEm });

        // Uma anotação final (resenha) por ciclo.
        builder.HasIndex(a => a.CicloId).IsUnique().HasFilter("tipo = 'final'").HasDatabaseName("ix_anotacoes_final_por_ciclo");

        builder.HasOne<Registro>().WithMany().HasForeignKey(a => a.RegistroId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Ciclo>().WithMany().HasForeignKey(a => a.CicloId).OnDelete(DeleteBehavior.Cascade);
    }
}
