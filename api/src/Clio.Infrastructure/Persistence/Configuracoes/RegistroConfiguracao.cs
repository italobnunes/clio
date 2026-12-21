using Clio.Domain.Acervos;
using Clio.Domain.Biblioteca;
using Clio.Domain.Obras;
using Clio.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clio.Infrastructure.Persistence.Configuracoes;

internal sealed class RegistroConfiguracao : IEntityTypeConfiguration<Registro>
{
    public void Configure(EntityTypeBuilder<Registro> builder)
    {
        builder.ToTable("registros");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever(); // Guid v7 do domínio

        builder.Property(r => r.Status).HasConversion<ConversorEnumTexto<StatusRegistro>>().HasMaxLength(32);

        // Uma obra entra uma vez na biblioteca de cada pessoa; releituras são ciclos.
        builder.HasIndex(r => new { r.UsuarioId, r.ObraId }).IsUnique();
        // Abas da biblioteca (1.6): registros de uma pessoa por status.
        builder.HasIndex(r => new { r.UsuarioId, r.Status });
        builder.HasIndex(r => r.ObraId);

        builder.HasOne<Usuario>().WithMany().HasForeignKey(r => r.UsuarioId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Obra>().WithMany().HasForeignKey(r => r.ObraId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(r => r.Ciclos).WithOne().HasForeignKey(c => c.RegistroId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(r => r.Eventos).WithOne().HasForeignKey(e => e.RegistroId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(r => r.Progresso).WithOne().HasForeignKey(h => h.RegistroId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(r => r.Ciclos).HasField("_ciclos");
        builder.Navigation(r => r.Eventos).HasField("_eventos");
        builder.Navigation(r => r.Progresso).HasField("_progresso");

        builder.Ignore(r => r.CicloAtual);
        builder.Ignore(r => r.TransicoesPermitidas);
        builder.Ignore(r => r.PodeConsumirDeNovo);
        builder.Ignore(r => r.Aclamado);

        builder.Property(r => r.Nota).HasPrecision(2, 1);
        // Filtro e ordem da biblioteca por nota e favoritos (1.8).
        builder.HasIndex(r => new { r.UsuarioId, r.Nota });
    }
}

internal sealed class CicloConfiguracao : IEntityTypeConfiguration<Ciclo>
{
    public void Configure(EntityTypeBuilder<Ciclo> builder)
    {
        builder.ToTable("ciclos");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever(); // novo ciclo achado pela navegação é inserido, não atualizado
        builder.HasIndex(c => new { c.RegistroId, c.Numero }).IsUnique();

        builder.Property(c => c.InicioPrecisao).HasConversion<ConversorEnumTexto<PrecisaoData>>().HasMaxLength(8);
        builder.Property(c => c.FimPrecisao).HasConversion<ConversorEnumTexto<PrecisaoData>>().HasMaxLength(8);
        builder.Property(c => c.Origem).HasConversion<ConversorEnumTexto<OrigemCiclo>>().HasMaxLength(16);
        builder.Property(c => c.MotivoAbandono).HasMaxLength(Registro.MotivoMaximo);
        builder.Property(c => c.ModoProgresso).HasConversion<ConversorEnumTexto<ModoProgresso>>().HasMaxLength(16);

        builder.Ignore(c => c.Inicio);
        builder.Ignore(c => c.Fim);

        // Lista de nomes (text[]): as tags padrão ficam no código, as da pessoa são as que ela já usou.
        builder.Property(c => c.OndeConsumiu).HasDefaultValueSql("'{}'::text[]");
    }
}

internal sealed class EventoStatusConfiguracao : IEntityTypeConfiguration<EventoStatus>
{
    public void Configure(EntityTypeBuilder<EventoStatus> builder)
    {
        builder.ToTable("eventos_status");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.De).HasConversion<ConversorEnumTexto<StatusRegistro>>().HasMaxLength(32);
        builder.Property(e => e.Para).HasConversion<ConversorEnumTexto<StatusRegistro>>().HasMaxLength(32);

        builder.HasIndex(e => new { e.RegistroId, e.Em });
        builder.HasOne<Ciclo>().WithMany().HasForeignKey(e => e.CicloId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class HistoricoProgressoConfiguracao : IEntityTypeConfiguration<HistoricoProgresso>
{
    public void Configure(EntityTypeBuilder<HistoricoProgresso> builder)
    {
        builder.ToTable("historico_progresso");
        builder.HasKey(h => h.Id);
        builder.Property(h => h.Id).ValueGeneratedNever();
        builder.Property(h => h.Modo).HasConversion<ConversorEnumTexto<ModoProgresso>>().HasMaxLength(16);

        // Gráfico de ritmo (por ciclo) e, depois, heatmap e Coroa da Constância (por registro e data).
        builder.HasIndex(h => new { h.CicloId, h.Em });
        builder.HasIndex(h => new { h.RegistroId, h.Em });
        builder.HasOne<Ciclo>().WithMany().HasForeignKey(h => h.CicloId).OnDelete(DeleteBehavior.Cascade);
    }
}
