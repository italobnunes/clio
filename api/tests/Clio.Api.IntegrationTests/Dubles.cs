using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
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

/// <summary>Armazenamento em memória. As URLs de envio apontam para cá; o teste "envia" com <see cref="Colocar"/>.</summary>
public sealed class ArmazenamentoFake : Clio.Infrastructure.Imagens.IArmazenamento
{
    public const string Base = "http://armazenamento.teste/";

    private readonly ConcurrentDictionary<string, (byte[] Dados, string Tipo)> _objetos = new();

    public IReadOnlyCollection<string> Chaves => [.. _objetos.Keys];

    public byte[]? Dados(string chave) => _objetos.TryGetValue(chave, out var o) ? o.Dados : null;

    /// <summary>Faz o papel do cliente: PUT na URL assinada.</summary>
    public void Colocar(string urlEnvio, byte[] dados, string tipo) =>
        _objetos[new Uri(urlEnvio).AbsolutePath.TrimStart('/')] = (dados, tipo);

    public Task<Uri> GerarUrlEnvioAsync(string chave, string tipo, DateTimeOffset expiraEm, CancellationToken ct) =>
        Task.FromResult(new Uri(Base + chave));

    public Task<Clio.Infrastructure.Imagens.ObjetoArmazenado?> LerAsync(string chave, long tamanhoMaximo, CancellationToken ct) =>
        Task.FromResult(_objetos.TryGetValue(chave, out var o)
            ? new Clio.Infrastructure.Imagens.ObjetoArmazenado(o.Dados.Length, o.Dados.Length > tamanhoMaximo ? null : o.Dados)
            : null);

    public Task GravarAsync(string chave, byte[] dados, string tipo, CancellationToken ct)
    {
        _objetos[chave] = (dados, tipo);
        return Task.CompletedTask;
    }

    public Task ApagarAsync(string chave, CancellationToken ct)
    {
        _objetos.TryRemove(chave, out _);
        return Task.CompletedTask;
    }

    public Task ApagarPrefixoAsync(string prefixo, CancellationToken ct)
    {
        foreach (var chave in _objetos.Keys.Where(k => k.StartsWith(prefixo, StringComparison.Ordinal)))
        {
            _objetos.TryRemove(chave, out _);
        }

        return Task.CompletedTask;
    }
}

/// <summary>
/// Guarda os jobs enfileirados; o teste decide quando rodá-los (<see cref="ExecutarAsync"/>), cada um
/// no seu escopo, como o Hangfire faria. Assim dá para ver o estado entre o pedido e o job.
/// </summary>
public sealed class FilaJobsFake(IServiceScopeFactory escopos) : Clio.Infrastructure.Jobs.IFilaJobs
{
    private readonly ConcurrentQueue<Func<IServiceProvider, Task>> _pendentes = new();

    public int Pendentes => _pendentes.Count;

    public void Enfileirar<T>(System.Linq.Expressions.Expression<Func<T, Task>> chamada)
        where T : notnull
    {
        var compilada = chamada.Compile();
        _pendentes.Enqueue(servicos => compilada(servicos.GetRequiredService<T>()));
    }

    public async Task ExecutarAsync()
    {
        while (_pendentes.TryDequeue(out var job))
        {
            await using var escopo = escopos.CreateAsyncScope();
            await job(escopo.ServiceProvider);
        }
    }
}
