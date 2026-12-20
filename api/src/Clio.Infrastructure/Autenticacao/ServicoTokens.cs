using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Clio.Infrastructure.Identity;
using Clio.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Clio.Infrastructure.Autenticacao;

public sealed record ParDeTokens(
    string TokenAcesso,
    DateTimeOffset AcessoExpiraEm,
    string TokenRenovacao,
    DateTimeOffset RenovacaoExpiraEm);

/// <summary>Emite o JWT de acesso e gerencia os refresh tokens rotativos.</summary>
public sealed partial class ServicoTokens(
    ClioDbContext db,
    IOptions<OpcoesAutenticacao> opcoes,
    TimeProvider relogio,
    ILogger<ServicoTokens> logger)
{
    private readonly OpcoesAutenticacao _opcoes = opcoes.Value;

    public static SymmetricSecurityKey ChaveDeAssinatura(OpcoesJwt jwt) => new(Encoding.UTF8.GetBytes(jwt.Chave));

    public async Task<ParDeTokens> EmitirAsync(Usuario usuario, string? userAgent, CancellationToken ct, Guid? familiaId = null)
    {
        var agora = relogio.GetUtcNow();
        var acessoExpira = agora.AddMinutes(_opcoes.Jwt.MinutosAcesso);

        var tokenAcesso = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _opcoes.Jwt.Emissor,
            Audience = _opcoes.Jwt.Audiencia,
            IssuedAt = agora.UtcDateTime,
            NotBefore = agora.UtcDateTime,
            Expires = acessoExpira.UtcDateTime,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, usuario.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, usuario.Email ?? ""),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            ]),
            SigningCredentials = new SigningCredentials(ChaveDeAssinatura(_opcoes.Jwt), SecurityAlgorithms.HmacSha256),
        });

        var tokenRenovacao = GerarTokenAleatorio();
        var sessao = new SessaoRefresh
        {
            Id = Guid.CreateVersion7(),
            UsuarioId = usuario.Id,
            FamiliaId = familiaId ?? Guid.CreateVersion7(),
            TokenHash = Hash(tokenRenovacao),
            CriadaEm = agora,
            ExpiraEm = agora.AddDays(_opcoes.DiasRenovacao),
            UserAgent = Truncar(userAgent, 256),
        };
        db.SessoesRefresh.Add(sessao);
        await db.SaveChangesAsync(ct);

        return new ParDeTokens(tokenAcesso, acessoExpira, tokenRenovacao, sessao.ExpiraEm);
    }

    /// <summary>Troca um refresh token válido por um novo par. Retorna null se inválido.</summary>
    public async Task<ParDeTokens?> RenovarAsync(string tokenRenovacao, string? userAgent, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(tokenRenovacao))
        {
            return null;
        }

        var hash = Hash(tokenRenovacao);
        var sessao = await db.SessoesRefresh.SingleOrDefaultAsync(s => s.TokenHash == hash, ct);
        var agora = relogio.GetUtcNow();

        if (sessao is null || sessao.RevogadaEm is not null || sessao.ExpiraEm <= agora)
        {
            return null;
        }

        if (sessao.UsadaEm is { } usadaEm)
        {
            if (agora - usadaEm > TimeSpan.FromSeconds(_opcoes.SegundosToleranciaReuso))
            {
                // Reuso fora da janela: o token pode ter sido roubado. Derruba a família inteira.
                LogReusoDetectado(logger, sessao.UsuarioId, sessao.FamiliaId);
                await RevogarFamiliaAsync(sessao.FamiliaId, ct);
                return null;
            }
        }
        else
        {
            sessao.UsadaEm = agora;
        }

        var usuario = await db.Users.SingleOrDefaultAsync(u => u.Id == sessao.UsuarioId, ct);
        if (usuario is null || (usuario.LockoutEnd is { } fim && fim > agora))
        {
            return null;
        }

        return await EmitirAsync(usuario, userAgent, ct, sessao.FamiliaId);
    }

    /// <summary>Encerra a sessão (família) à qual o token pertence. Idempotente.</summary>
    public async Task SairAsync(string tokenRenovacao, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(tokenRenovacao))
        {
            return;
        }

        var hash = Hash(tokenRenovacao);
        var familia = await db.SessoesRefresh.Where(s => s.TokenHash == hash).Select(s => (Guid?)s.FamiliaId).SingleOrDefaultAsync(ct);
        if (familia is { } id)
        {
            await RevogarFamiliaAsync(id, ct);
        }
    }

    /// <summary>Encerra todas as sessões do usuário (troca de senha, suspensão).</summary>
    public Task RevogarTodasAsync(Guid usuarioId, CancellationToken ct) =>
        db.SessoesRefresh
            .Where(s => s.UsuarioId == usuarioId && s.RevogadaEm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevogadaEm, relogio.GetUtcNow()), ct);

    private Task<int> RevogarFamiliaAsync(Guid familiaId, CancellationToken ct) =>
        db.SessoesRefresh
            .Where(s => s.FamiliaId == familiaId && s.RevogadaEm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevogadaEm, relogio.GetUtcNow()), ct);

    private static string GerarTokenAleatorio() => Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));

    private static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string? Truncar(string? valor, int maximo) =>
        valor is null ? null : valor.Length <= maximo ? valor : valor[..maximo];

    [LoggerMessage(Level = LogLevel.Warning, Message = "Reuso de refresh token detectado; família {FamiliaId} do usuário {UsuarioId} revogada.")]
    private static partial void LogReusoDetectado(ILogger logger, Guid usuarioId, Guid familiaId);
}
