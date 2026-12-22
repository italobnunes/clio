using Clio.Domain.Contas;
using Clio.Domain.Obras;
using Clio.Infrastructure.Autenticacao;
using Clio.Infrastructure.Identity;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Clio.Infrastructure.Persistence;

public sealed class ClioDbContext(DbContextOptions<ClioDbContext> options)
    : IdentityDbContext<Usuario, IdentityRole<Guid>, Guid>(options), IDataProtectionKeyContext
{
    /// <summary>
    /// Chaves do Data Protection (tokens de e-mail, link mágico, redefinição de senha): no banco,
    /// para sobreviverem a deploys e valerem em mais de uma instância (docs/10 §8).
    /// </summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    public DbSet<Perfil> Perfis => Set<Perfil>();
    public DbSet<SessaoRefresh> SessoesRefresh => Set<SessaoRefresh>();
    public DbSet<Preferencias> Preferencias => Set<Preferencias>();
    public DbSet<Obra> Obras => Set<Obra>();
    public DbSet<Pessoa> Pessoas => Set<Pessoa>();
    public DbSet<Genero> Generos => Set<Genero>();
    public DbSet<Clio.Domain.Estatisticas.Meta> Metas => Set<Clio.Domain.Estatisticas.Meta>();
    public DbSet<Contas.Exportacao> Exportacoes => Set<Contas.Exportacao>();
    public DbSet<Clio.Domain.Biblioteca.Anotacao> Anotacoes => Set<Clio.Domain.Biblioteca.Anotacao>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Tabelas do Identity no mesmo padrão do restante do banco.
        builder.Entity<Usuario>().ToTable("usuarios");
        builder.Entity<IdentityRole<Guid>>().ToTable("papeis");
        builder.Entity<IdentityUserRole<Guid>>().ToTable("usuario_papeis");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("usuario_claims");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("papel_claims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("usuario_logins");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("usuario_tokens");
        builder.Entity<DataProtectionKey>().ToTable("chaves_protecao_dados");

        // Busca em pt-BR (acentos e erros de digitação) e username sem diferenciar maiúsculas.
        builder.HasPostgresExtension("unaccent");
        builder.HasPostgresExtension("pg_trgm");
        builder.HasPostgresExtension("citext");

        builder.ApplyConfigurationsFromAssembly(typeof(ClioDbContext).Assembly);
    }
}
