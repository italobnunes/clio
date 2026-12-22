using System.Linq.Expressions;
using Hangfire;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Clio.Infrastructure.Jobs;

/// <summary>
/// Trabalho em segundo plano (T2, docs/10 §3.7). Quem pede não espera: a fila executa depois,
/// com novas tentativas em caso de falha. A chamada é serializada, então os argumentos devem ser
/// simples (ids, textos), nunca entidades.
/// </summary>
public interface IFilaJobs
{
    void Enfileirar<T>(Expression<Func<T, Task>> chamada)
        where T : notnull;
}

/// <summary>Seção "Jobs". Desligado, a API não sobe o servidor do Hangfire (testes).</summary>
public sealed class OpcoesJobs
{
    public const string Secao = "Jobs";

    public bool Ativo { get; set; } = true;
}

public sealed class FilaHangfire(IBackgroundJobClient cliente) : IFilaJobs
{
    public void Enfileirar<T>(Expression<Func<T, Task>> chamada)
        where T : notnull => cliente.Enqueue(chamada);
}

/// <summary>
/// Registra os jobs recorrentes ao subir (depois da validação das opções). Se o banco não
/// responder, só registra o erro: a API sobe e o agendamento é refeito na próxima subida.
/// </summary>
internal sealed partial class AgendaJobsRecorrentes(IRecurringJobManager agenda, ILogger<AgendaJobsRecorrentes> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            agenda.AddOrUpdate<Contas.ServicoExportacao>("limpar-exportacoes", s => s.LimparAsync(CancellationToken.None), Cron.Daily(4));
            agenda.AddOrUpdate<Idempotencia.ServicoIdempotencia>(
                "limpar-chaves-idempotencia", s => s.LimparAsync(CancellationToken.None), Cron.Daily(4, 30));
            agenda.AddOrUpdate<Obras.ServicoObras>(
                "sincronizar-obras-tmdb", s => s.SincronizarDesatualizadasAsync(CancellationToken.None), Cron.Daily(3));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogFalha(logger, ex);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Error, Message = "Não foi possível registrar os jobs recorrentes.")]
    private static partial void LogFalha(ILogger logger, Exception ex);
}
