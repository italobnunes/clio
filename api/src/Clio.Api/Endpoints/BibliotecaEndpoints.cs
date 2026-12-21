using System.Security.Claims;
using Clio.Domain.Acervos;
using Clio.Domain.Biblioteca;
using Clio.Domain.Obras;
using Clio.Infrastructure.Imagens;
using Clio.Infrastructure.Biblioteca;
using Clio.Infrastructure.Obras;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Clio.Api.Endpoints;

/// <summary>Biblioteca de Alexandria (docs/03 §2.1): o acervo da pessoa, por acervo e status.</summary>
internal static class BibliotecaEndpoints
{
    private const int TamanhoPadrao = 48;

    public static RouteGroupBuilder MapBibliotecaEndpoints(this RouteGroupBuilder v1)
    {
        v1.MapGet("/biblioteca", async Task<Results<Ok<BibliotecaResposta>, ValidationProblem, UnauthorizedHttpResult>> (
            string? acervo, string? status, string? genero, int? ano, string? ordem, int? pagina, int? tamanho,
            decimal? nota, string? consumo, bool? favoritos,
            ClaimsPrincipal principal, ServicoBiblioteca servico, UrlsImagem urls, CancellationToken ct) =>
        {
            if (!Guid.TryParse(principal.FindFirstValue("sub"), out var usuarioId))
            {
                return TypedResults.Unauthorized();
            }

            var erros = new Dictionary<string, string[]>();
            var tipo = Ler<TipoObra>(acervo, "acervo", "Acervo desconhecido.", erros);
            var aba = Ler<StatusRegistro>(status, "status", "Status desconhecido.", erros) ?? StatusRegistro.EmCurso;
            var ordenacao = Ler<OrdemBiblioteca>(ordem, "ordem", "Use recentes, titulo ou nota.", erros) ?? OrdemBiblioteca.Recentes;
            if (pagina is < 1)
            {
                erros["pagina"] = ["A página começa em 1."];
            }

            if (nota is { } n && (n < Registro.NotaMinima || n > Registro.NotaMaxima))
            {
                erros["nota"] = ["A nota mínima vai de 0,5 a 5."];
            }

            if (tamanho is < 1 or > FiltroBiblioteca.TamanhoMaximo)
            {
                erros["tamanho"] = [$"Entre 1 e {FiltroBiblioteca.TamanhoMaximo} itens por página."];
            }

            if (erros.Count > 0)
            {
                return TypedResults.ValidationProblem(erros, title: "Confira os filtros.");
            }

            var filtro = new FiltroBiblioteca(
                tipo, aba, genero, ano, ordenacao, pagina ?? 1, tamanho ?? TamanhoPadrao, nota, consumo, favoritos ?? false);
            return TypedResults.Ok(BibliotecaResposta.De(await servico.ListarAsync(usuarioId, filtro, ct), filtro.Pagina, urls));
        })
        .RequireAuthorization()
        .WithTags("Biblioteca")
        .WithName("ListarBiblioteca")
        .WithDescription(
            "acervo: livro, filme ou serie (vazio = todos). status: aba (padrão em_curso). genero: slug. " +
            "ano: período (ano em que terminou; sem término, o de início; sem datas, o de entrada). ordem: recentes (padrão), titulo ou nota. " +
            "nota: nota mínima (5 = aclamados). consumo: uma tag de onde consumiu, em qualquer ciclo. favoritos: só os da lucerna.")
        .WithSummary("Itens da biblioteca de uma aba, com a contagem de todas as abas e os gêneros e anos que existem no acervo.");

        return v1;
    }

    private static T? Ler<T>(string? codigo, string campo, string mensagem, Dictionary<string, string[]> erros)
        where T : struct, Enum
    {
        if (string.IsNullOrEmpty(codigo))
        {
            return null;
        }

        if (CodigoEnum.TentarLer<T>(codigo, out var valor))
        {
            return valor;
        }

        erros[campo] = [mensagem];
        return null;
    }
}

internal sealed record TemporadaCurtaResposta(int Numero, int TotalEpisodios);

/// <summary>A obra como o cartão da biblioteca precisa: sem sinopse nem créditos completos.</summary>
internal sealed record ObraItemResposta(
    Guid Id,
    TipoObra Tipo,
    string Titulo,
    int? Ano,
    string? CreditoPrincipal,
    StatusValidacao StatusValidacao,
    SituacaoPublicacao? SituacaoPublicacao,
    IReadOnlyList<string> Generos,
    IReadOnlyList<TemporadaCurtaResposta> Temporadas,
    ImagemResposta? Capa);

internal sealed record ItemBibliotecaResposta(
    Guid RegistroId,
    ObraItemResposta Obra,
    StatusRegistro Status,
    int Ciclo,
    DataResposta? Inicio,
    DataResposta? Fim,
    DateTimeOffset AtualizadoEm,
    decimal? Nota,
    bool Favorito,
    bool Aclamado,
    ProgressoResposta Progresso)
{
    public static ItemBibliotecaResposta De(ItemBiblioteca item, UrlsImagem urls)
    {
        var (r, o, progresso) = item;
        var ciclo = r.CicloAtual;
        var resumo = ServicoObras.Resumir(o);
        return new(
            r.Id,
            new ObraItemResposta(
                o.Id, o.Tipo, o.Titulo, o.Ano, resumo.CreditoPrincipal, o.StatusValidacao, o.SituacaoPublicacao,
                [.. o.Generos.Select(g => g.Slug)],
                [.. o.Temporadas.OrderBy(t => t.Numero).Select(t => new TemporadaCurtaResposta(t.Numero, t.TotalEpisodios))],
                ImagemResposta.De(urls.Capa(o.Id, o.CapaVersao, o.CapaOrigem))),
            r.Status,
            ciclo.Numero,
            DataResposta.De(ciclo.Inicio),
            DataResposta.De(ciclo.Fim),
            r.AtualizadoEm,
            r.Nota,
            r.Favorito,
            r.Aclamado,
            ProgressoResposta.De(r, progresso));
    }
}

internal sealed record ContagemStatusResposta(StatusRegistro Status, int Total);

internal sealed record BibliotecaResposta(
    IReadOnlyList<ItemBibliotecaResposta> Itens,
    int Pagina,
    bool TemMais,
    IReadOnlyList<ContagemStatusResposta> Contagem,
    IReadOnlyList<GeneroResposta> Generos,
    IReadOnlyList<int> Anos,
    IReadOnlyList<string> Consumos)
{
    /// <summary>Ordem das abas de docs/03 §2.1; abas vazias vêm com zero.</summary>
    private static readonly StatusRegistro[] Abas =
        [StatusRegistro.EmCurso, StatusRegistro.EmPausa, StatusRegistro.Desejado, StatusRegistro.Concluido, StatusRegistro.Abandonado];

    public static BibliotecaResposta De(PaginaBiblioteca p, int pagina, UrlsImagem urls) => new(
        [.. p.Itens.Select(i => ItemBibliotecaResposta.De(i, urls))],
        pagina,
        p.TemMais,
        [.. Abas.Select(s => new ContagemStatusResposta(s, p.Contagem.GetValueOrDefault(s)))],
        [.. p.Generos.Select(g => new GeneroResposta(g.Slug, g.Nome))],
        p.Anos,
        p.Consumos);
}
