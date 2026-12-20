using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Clio.Infrastructure.Autenticacao;
using Clio.Infrastructure.Email;

namespace Clio.Api.IntegrationTests;

/// <summary>Guarda os e-mails "enviados" para os testes lerem os links.</summary>
public sealed partial class CaixaDeEmailsFake : IEnviadorEmail
{
    private readonly ConcurrentQueue<EmailMensagem> _mensagens = new();

    public Task EnviarAsync(EmailMensagem mensagem, CancellationToken ct)
    {
        _mensagens.Enqueue(mensagem);
        return Task.CompletedTask;
    }

    public IReadOnlyList<EmailMensagem> Para(string email) =>
        [.. _mensagens.Where(m => m.Para.Equals(email, StringComparison.OrdinalIgnoreCase))];

    public EmailMensagem Ultima(string email)
    {
        var mensagens = Para(email);
        return mensagens.Count > 0 ? mensagens[^1] : throw new InvalidOperationException($"Nenhum e-mail para {email}.");
    }

    /// <summary>Extrai (caminho, usuarioId, token) do link do último e-mail.</summary>
    public (string Caminho, Guid UsuarioId, string Token) LinkDoUltimo(string email)
    {
        var m = RegexLink().Match(Ultima(email).Texto);
        if (!m.Success)
        {
            throw new InvalidOperationException("E-mail sem link com token.");
        }

        return (m.Groups["caminho"].Value, Guid.Parse(m.Groups["u"].Value), m.Groups["t"].Value);
    }

    [GeneratedRegex(@"https?://[^/\s]+(?<caminho>/[^\s?]*)\?u=(?<u>[0-9a-fA-F-]{36})&t=(?<t>[A-Za-z0-9_-]+)")]
    private static partial Regex RegexLink();
}

/// <summary>Aceita tokens registrados pelo teste no lugar do Google real.</summary>
public sealed class GoogleFake : IValidadorTokenGoogle
{
    private readonly ConcurrentDictionary<string, IdentidadeExterna> _tokens = new();

    public bool Habilitado => true;

    public string RegistrarToken(string email, string nome, bool emailVerificado = true)
    {
        var token = $"token-google-{Guid.NewGuid():N}";
        _tokens[token] = new IdentidadeExterna(ValidadorTokenGoogle.Provedor, $"google-{email}", email, emailVerificado, nome);
        return token;
    }

    public Task<IdentidadeExterna?> ValidarAsync(string idToken, CancellationToken ct) =>
        Task.FromResult(_tokens.TryGetValue(idToken, out var identidade) ? identidade : null);
}
