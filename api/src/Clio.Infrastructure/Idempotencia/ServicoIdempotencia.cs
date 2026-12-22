using Clio.Infrastructure.Identity;
using Clio.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clio.Infrastructure.Idempotencia;

/// <summary>
/// Resposta guardada de uma escrita feita com <c>Idempotency-Key</c> (docs/10 §3.2). Enquanto
/// <see cref="StatusCode"/> é nulo, a primeira requisição com a chave ainda está em andamento.
/// </summary>
public sealed class ChaveIdempotencia
{
    public Guid UsuarioId { get; set; }
    public string Chave { get; set; } = "";

    /// <summary>Hash do método, caminho e corpo: a mesma chave não vale para outra requisição.</summary>
    public string Impressao { get; set; } = "";

    public int? StatusCode { get; set; }
    public string? ContentType { get; set; }
    public string? Corpo { get; set; }
    public string? Location { get; set; }
    public DateTimeOffset CriadaEm { get; set; }
}

internal sealed class ChaveIdempotenciaConfiguracao : IEntityTypeConfiguration<ChaveIdempotencia>
{
    public void Configure(EntityTypeBuilder<ChaveIdempotencia> builder)
    {
        builder.ToTable("chaves_idempotencia");
        builder.HasKey(c => new { c.UsuarioId, c.Chave });
        builder.Property(c => c.Chave).HasMaxLength(ServicoIdempotencia.ChaveMaxima);
        builder.Property(c => c.Impressao).HasMaxLength(64).IsRequired();
        builder.Property(c => c.ContentType).HasMaxLength(100);
        // Texto, não jsonb: a resposta repetida sai byte a byte igual à primeira.
        builder.Property(c => c.Corpo).HasColumnType("text");
        builder.Property(c => c.Location).HasMaxLength(500);
        builder.HasIndex(c => c.CriadaEm);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(c => c.UsuarioId).OnDelete(DeleteBehavior.Cascade);
    }
}

public abstract record ReservaIdempotencia
{
    /// <summary>Chave nova (ou vencida): a requisição segue e a resposta é guardada no fim.</summary>
    public sealed record Nova : ReservaIdempotencia;

    /// <summary>Mesma requisição já respondida: devolve a resposta guardada.</summary>
    public sealed record Repetida(int StatusCode, string? ContentType, string? Corpo, string? Location) : ReservaIdempotencia;

    /// <summary>A primeira requisição com esta chave ainda não terminou.</summary>
    public sealed record EmAndamento : ReservaIdempotencia;

    /// <summary>A chave já foi usada para outra requisição.</summary>
    public sealed record Reutilizada : ReservaIdempotencia;
}

/// <summary>
/// Guarda as respostas das escritas feitas com <c>Idempotency-Key</c> por 24 horas, para que a fila
/// offline (1.14) e novas tentativas nunca gravem duas vezes. Usa SQL direto para não se misturar
/// com o rastreamento do EF da própria requisição.
/// </summary>
public sealed class ServicoIdempotencia(ClioDbContext db, TimeProvider relogio)
{
    public const int ChaveMaxima = 100;
    /// <summary>
    /// Quanto tempo uma chave vale. Uma semana: a fila offline (1.14) pode reenviar dias depois, e
    /// a mesma chave não pode virar uma segunda escrita.
    /// </summary>
    public static readonly TimeSpan Validade = TimeSpan.FromDays(7);

    public async Task<ReservaIdempotencia> ReservarAsync(Guid usuarioId, string chave, string impressao, CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        var vencidaAntes = agora - Validade;

        // Insere a reserva; se a chave existe mas venceu, ela é reaproveitada.
        var afetadas = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO chaves_idempotencia (usuario_id, chave, impressao, criada_em)
            VALUES ({usuarioId}, {chave}, {impressao}, {agora})
            ON CONFLICT (usuario_id, chave) DO UPDATE
                SET impressao = excluded.impressao, criada_em = excluded.criada_em,
                    status_code = NULL, content_type = NULL, corpo = NULL, location = NULL
                WHERE chaves_idempotencia.criada_em < {vencidaAntes}
            """, ct);
        if (afetadas > 0)
        {
            return new ReservaIdempotencia.Nova();
        }

        var existente = await db.Set<ChaveIdempotencia>().AsNoTracking()
            .SingleOrDefaultAsync(c => c.UsuarioId == usuarioId && c.Chave == chave, ct);
        if (existente is null)
        {
            // Apagada entre o INSERT e a leitura (a primeira falhou): pode tentar de novo.
            return new ReservaIdempotencia.EmAndamento();
        }

        if (existente.Impressao != impressao)
        {
            return new ReservaIdempotencia.Reutilizada();
        }

        return existente.StatusCode is { } status
            ? new ReservaIdempotencia.Repetida(status, existente.ContentType, existente.Corpo, existente.Location)
            : new ReservaIdempotencia.EmAndamento();
    }

    public Task ConcluirAsync(Guid usuarioId, string chave, int statusCode, string? contentType, string? corpo, string? location, CancellationToken ct) =>
        db.Set<ChaveIdempotencia>()
            .Where(c => c.UsuarioId == usuarioId && c.Chave == chave)
            .ExecuteUpdateAsync(s => s
                .SetProperty(c => c.StatusCode, statusCode)
                .SetProperty(c => c.ContentType, contentType)
                .SetProperty(c => c.Corpo, corpo)
                .SetProperty(c => c.Location, location), ct);

    /// <summary>Job diário: apaga as chaves vencidas.</summary>
    public Task<int> LimparAsync(CancellationToken ct)
    {
        var vencidaAntes = relogio.GetUtcNow() - Validade;
        return db.Set<ChaveIdempotencia>().Where(c => c.CriadaEm < vencidaAntes).ExecuteDeleteAsync(ct);
    }

    /// <summary>A requisição falhou sem resposta definitiva: libera a chave para outra tentativa.</summary>
    public Task LiberarAsync(Guid usuarioId, string chave, CancellationToken ct) =>
        db.Set<ChaveIdempotencia>()
            .Where(c => c.UsuarioId == usuarioId && c.Chave == chave && c.StatusCode == null)
            .ExecuteDeleteAsync(ct);
}
