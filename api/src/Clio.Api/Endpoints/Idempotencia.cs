using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Clio.Infrastructure.Idempotencia;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

namespace Clio.Api.Endpoints;

/// <summary>
/// Cabeçalho <c>Idempotency-Key</c> nas escritas (docs/10 §3.2): a mesma chave, para a mesma
/// requisição, devolve a resposta guardada em vez de gravar de novo. Opcional para quem chama.
/// </summary>
internal static class Idempotencia
{
    public const string Cabecalho = "Idempotency-Key";
    public const string CabecalhoRepeticao = "Idempotent-Replayed";

    public static RouteHandlerBuilder ComIdempotencia(this RouteHandlerBuilder rota) => rota
        .AddEndpointFilter<FiltroIdempotencia>()
        .ProducesProblem(StatusCodes.Status409Conflict)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
        .AddOpenApiOperationTransformer((operacao, _, _) =>
        {
            operacao.Parameters ??= [];
            operacao.Parameters.Add(new OpenApiParameter
            {
                Name = Cabecalho,
                In = ParameterLocation.Header,
                Required = false,
                Description = "Chave única da intenção (ex.: UUID). Repetir a chave devolve a mesma resposta, sem gravar de novo. Vale por 24 horas.",
                Schema = new OpenApiSchema { Type = JsonSchemaType.String, MaxLength = ServicoIdempotencia.ChaveMaxima },
            });
            return Task.CompletedTask;
        });

    private sealed class FiltroIdempotencia(ServicoIdempotencia servico, IOptions<JsonOptions> json) : IEndpointFilter
    {
        public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext contexto, EndpointFilterDelegate proximo)
        {
            var http = contexto.HttpContext;
            var chave = http.Request.Headers[Cabecalho].ToString();
            if (chave.Length == 0
                || !Guid.TryParse(http.User.FindFirstValue("sub"), out var usuarioId))
            {
                return await proximo(contexto);
            }

            if (chave.Length > ServicoIdempotencia.ChaveMaxima || chave.Any(c => c is < '!' or > '~'))
            {
                return Problema(StatusCodes.Status400BadRequest, "idempotency_key_invalida",
                    $"{Cabecalho} precisa ter de 1 a {ServicoIdempotencia.ChaveMaxima} caracteres ASCII visíveis.");
            }

            var ct = http.RequestAborted;
            var reserva = await servico.ReservarAsync(usuarioId, chave, Impressao(contexto), ct);
            switch (reserva)
            {
                case ReservaIdempotencia.Repetida r:
                    return new RespostaRepetida(r);
                case ReservaIdempotencia.EmAndamento:
                    return Problema(StatusCodes.Status409Conflict, "requisicao_em_andamento",
                        "Uma requisição com esta chave ainda está em andamento. Tente de novo em instantes.");
                case ReservaIdempotencia.Reutilizada:
                    return Problema(StatusCodes.Status422UnprocessableEntity, "idempotency_key_reutilizada",
                        "Esta chave já foi usada para outra requisição.");
            }

            object? resultado;
            try
            {
                resultado = await proximo(contexto);
            }
            catch
            {
                await servico.LiberarAsync(usuarioId, chave, CancellationToken.None);
                throw;
            }

            var final = resultado;
            while (final is INestedHttpResult aninhado)
            {
                final = aninhado.Result;
            }

            // 5xx e respostas desconhecidas não são definitivas: a chave fica livre para outra tentativa.
            if (final is IStatusCodeHttpResult { StatusCode: { } status } && status < 500)
            {
                var corpo = final is IValueHttpResult { Value: { } valor }
                    ? JsonSerializer.Serialize(valor, valor.GetType(), json.Value.SerializerOptions)
                    : null;
                var tipo = corpo is null ? null : (final as IContentTypeHttpResult)?.ContentType ?? "application/json";
                var location = final switch
                {
                    IResult r when r.GetType().GetProperty("Location")?.GetValue(r) is string l => l,
                    _ => null,
                };
                await servico.ConcluirAsync(usuarioId, chave, status, tipo, corpo, location, CancellationToken.None);
            }
            else
            {
                await servico.LiberarAsync(usuarioId, chave, CancellationToken.None);
            }

            return resultado;
        }

        /// <summary>Método, rota e argumentos de contrato (corpo e parâmetros), sem os serviços injetados.</summary>
        private string Impressao(EndpointFilterInvocationContext contexto)
        {
            var http = contexto.HttpContext;
            var texto = new StringBuilder()
                .Append(http.Request.Method).Append(' ').Append(http.Request.Path).Append('\n');
            foreach (var argumento in contexto.Arguments)
            {
                if (argumento is not null && argumento.GetType().Namespace == typeof(Idempotencia).Namespace)
                {
                    texto.Append(JsonSerializer.Serialize(argumento, argumento.GetType(), json.Value.SerializerOptions)).Append('\n');
                }
            }

            return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(texto.ToString())));
        }

        private static ProblemHttpResult Problema(int status, string codigo, string titulo) =>
            TypedResults.Problem(title: titulo, statusCode: status,
                extensions: new Dictionary<string, object?> { ["codigo"] = codigo });
    }

    /// <summary>A resposta guardada, devolvida como veio da primeira vez.</summary>
    private sealed class RespostaRepetida(ReservaIdempotencia.Repetida guardada) : IResult, IStatusCodeHttpResult
    {
        public int? StatusCode => guardada.StatusCode;

        public async Task ExecuteAsync(HttpContext httpContext)
        {
            var resposta = httpContext.Response;
            resposta.StatusCode = guardada.StatusCode;
            resposta.Headers[CabecalhoRepeticao] = "true";
            if (guardada.Location is { } location)
            {
                resposta.Headers.Location = location;
            }

            if (guardada.Corpo is { } corpo)
            {
                resposta.ContentType = guardada.ContentType ?? "application/json";
                await resposta.WriteAsync(corpo, httpContext.RequestAborted);
            }
        }
    }
}
