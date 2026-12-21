using Clio.Domain.Acervos;
using Clio.Domain.Obras;
using Clio.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clio.Infrastructure.Persistence.Configuracoes;

internal sealed class ObraConfiguracao : IEntityTypeConfiguration<Obra>
{
    public void Configure(EntityTypeBuilder<Obra> builder)
    {
        builder.ToTable("obras");
        builder.HasKey(o => o.Id);

        builder.Property(o => o.Tipo).HasConversion<ConversorEnumTexto<TipoObra>>().HasMaxLength(32);
        builder.Property(o => o.SituacaoPublicacao).HasConversion<ConversorEnumTexto<SituacaoPublicacao>>().HasMaxLength(32);
        builder.Property(o => o.StatusValidacao).HasConversion<ConversorEnumTexto<StatusValidacao>>().HasMaxLength(32);

        builder.Property(o => o.Titulo).HasMaxLength(ValidacaoObra.TituloMaximo).IsRequired();
        builder.Property(o => o.TituloOriginal).HasMaxLength(ValidacaoObra.TituloMaximo);
        builder.Property(o => o.TituloNormalizado).HasMaxLength(ValidacaoObra.TituloMaximo).IsRequired();
        builder.Property(o => o.TituloOriginalNormalizado).HasMaxLength(ValidacaoObra.TituloMaximo);
        builder.Property(o => o.Sinopse).HasMaxLength(ValidacaoObra.SinopseMaxima);

        // Busca de duplicatas: mesmo acervo + título (traduzido ou original).
        builder.HasIndex(o => new { o.Tipo, o.TituloNormalizado });
        builder.HasIndex(o => new { o.Tipo, o.TituloOriginalNormalizado });
        builder.HasIndex(o => o.CriadaPor);

        // Busca global (1.3): trigramas sobre os títulos já normalizados (sem acento e caixa),
        // para "dom casmuro" achar "Dom Casmurro".
        builder.HasIndex(o => o.TituloNormalizado)
            .HasMethod("gin")
            .HasOperators("gin_trgm_ops");
        builder.HasIndex(o => o.TituloOriginalNormalizado)
            .HasMethod("gin")
            .HasOperators("gin_trgm_ops");

        builder.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(o => o.CriadaPor)
            .OnDelete(DeleteBehavior.SetNull);

        builder.Ignore(o => o.TotalEpisodios);

        builder.OwnsMany(o => o.Temporadas, t =>
        {
            t.ToTable("temporadas");
            t.WithOwner().HasForeignKey("ObraId");
            t.HasKey("ObraId", nameof(Temporada.Numero));
            t.Property(x => x.Titulo).HasMaxLength(ValidacaoObra.TituloMaximo);
        });

        builder.OwnsMany(o => o.Creditos, c =>
        {
            c.ToTable("obra_creditos");
            c.WithOwner().HasForeignKey("ObraId");
            c.HasKey("ObraId", nameof(Credito.PessoaId), nameof(Credito.Papel));
            c.Property(x => x.Papel).HasConversion<ConversorEnumTexto<PapelCredito>>().HasMaxLength(32);
            c.HasOne(x => x.Pessoa).WithMany().HasForeignKey(x => x.PessoaId).OnDelete(DeleteBehavior.Restrict);
            c.HasIndex(x => x.PessoaId);
        });

        builder.OwnsMany(o => o.IdsExternos, i =>
        {
            i.ToTable("obra_ids_externos");
            i.WithOwner().HasForeignKey("ObraId");
            i.HasKey("ObraId", nameof(IdExterno.Fonte), nameof(IdExterno.Valor));
            i.Property(x => x.Fonte).HasConversion<ConversorEnumTexto<FonteExterna>>().HasMaxLength(32);
            i.Property(x => x.Valor).HasMaxLength(64).IsRequired();

            // O mesmo ISBN (ou ID do TMDB…) não pode estar em duas obras.
            i.HasIndex(x => new { x.Fonte, x.Valor }).IsUnique();
        });

        builder.HasMany(o => o.Generos)
            .WithMany()
            .UsingEntity("obra_generos");
    }
}

internal sealed class PessoaConfiguracao : IEntityTypeConfiguration<Pessoa>
{
    public void Configure(EntityTypeBuilder<Pessoa> builder)
    {
        builder.ToTable("pessoas");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Nome).HasMaxLength(Pessoa.NomeMaximo).IsRequired();
        builder.Property(p => p.NomeNormalizado).HasMaxLength(Pessoa.NomeMaximo).IsRequired();

        // Trigramas para a busca; o GIN do pg_trgm também atende a igualdade (reuso de pessoa).
        builder.HasIndex(p => p.NomeNormalizado)
            .HasMethod("gin")
            .HasOperators("gin_trgm_ops");
    }
}

internal sealed class GeneroConfiguracao : IEntityTypeConfiguration<Genero>
{
    public void Configure(EntityTypeBuilder<Genero> builder)
    {
        builder.ToTable("generos");
        builder.HasKey(g => g.Id);
        builder.Property(g => g.Id).ValueGeneratedNever();
        builder.Property(g => g.Slug).HasMaxLength(50).IsRequired();
        builder.Property(g => g.Nome).HasMaxLength(60).IsRequired();
        builder.HasIndex(g => g.Slug).IsUnique();
        builder.HasData(TaxonomiaGeneros.Todos);
    }
}

/// <summary>
/// Gêneros do lançamento, um conjunto só para os três acervos. Ids fixos: mudar um nome é
/// seguro; remover exige migração de dados. Novos gêneros entram com ids novos.
/// </summary>
internal static class TaxonomiaGeneros
{
    public static readonly Genero[] Todos =
    [
        new(1, "acao", "Ação"),
        new(2, "animacao", "Animação"),
        new(3, "aventura", "Aventura"),
        new(4, "biografia", "Biografia"),
        new(5, "comedia", "Comédia"),
        new(6, "crime", "Crime"),
        new(7, "documentario", "Documentário"),
        new(8, "drama", "Drama"),
        new(9, "fantasia", "Fantasia"),
        new(10, "ficcao-cientifica", "Ficção científica"),
        new(11, "filosofia", "Filosofia"),
        new(12, "guerra", "Guerra"),
        new(13, "historia", "História"),
        new(14, "infantil", "Infantil"),
        new(15, "misterio", "Mistério"),
        new(16, "musical", "Musical"),
        new(17, "nao-ficcao", "Não-ficção"),
        new(18, "poesia", "Poesia"),
        new(19, "romance", "Romance"),
        new(20, "suspense", "Suspense"),
        new(21, "terror", "Terror"),
        new(22, "western", "Faroeste"),
        new(23, "mitologia", "Mitologia"),
        new(24, "jovem-adulto", "Jovem adulto"),
    ];
}
