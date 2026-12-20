using Google.Apis.Auth;
using Microsoft.Extensions.Options;

namespace Clio.Infrastructure.Autenticacao;

/// <summary>Identidade extraída de um ID token externo já validado.</summary>
public sealed record IdentidadeExterna(string Provedor, string IdExterno, string Email, bool EmailVerificado, string? Nome);

public interface IValidadorTokenGoogle
{
    bool Habilitado { get; }

    /// <summary>Valida assinatura, emissor, audiência e validade. Retorna null se inválido.</summary>
    Task<IdentidadeExterna?> ValidarAsync(string idToken, CancellationToken ct);
}

public sealed class ValidadorTokenGoogle(IOptions<OpcoesAutenticacao> opcoes) : IValidadorTokenGoogle
{
    public const string Provedor = "Google";

    public bool Habilitado => opcoes.Value.GoogleClientIds.Length > 0;

    public async Task<IdentidadeExterna?> ValidarAsync(string idToken, CancellationToken ct)
    {
        if (!Habilitado || string.IsNullOrWhiteSpace(idToken))
        {
            return null;
        }

        try
        {
            var payload = await GoogleJsonWebSignature.ValidateAsync(idToken, new GoogleJsonWebSignature.ValidationSettings
            {
                Audience = opcoes.Value.GoogleClientIds,
            });
            return new IdentidadeExterna(Provedor, payload.Subject, payload.Email, payload.EmailVerified, payload.Name);
        }
        catch (InvalidJwtException)
        {
            return null;
        }
    }
}
