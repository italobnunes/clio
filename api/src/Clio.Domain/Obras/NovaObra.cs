using Clio.Domain.Acervos;

namespace Clio.Domain.Obras;

public sealed record NovaTemporada(int Numero, int TotalEpisodios, string? Titulo = null, int? DuracaoMediaEpisodioMin = null);

public sealed record NovoCredito(string? Nome, PapelCredito Papel);

/// <summary>Dados de uma obra a cadastrar, como chegam do formulário (ainda não validados).</summary>
public sealed record NovaObra(
    TipoObra Tipo,
    string? Titulo,
    string? TituloOriginal = null,
    int? Ano = null,
    string? Sinopse = null,
    int? TotalPaginas = null,
    int? DuracaoMin = null,
    SituacaoPublicacao? SituacaoPublicacao = null,
    IReadOnlyList<NovaTemporada>? Temporadas = null,
    IReadOnlyList<NovoCredito>? Creditos = null,
    IReadOnlyList<string>? Generos = null,
    string? Isbn = null)
{
    public IReadOnlyList<NovaTemporada> TemporadasOuVazio => Temporadas ?? [];
    public IReadOnlyList<NovoCredito> CreditosOuVazio => Creditos ?? [];
    public IReadOnlyList<string> GenerosOuVazio => Generos ?? [];
}

/// <summary>
/// Regras de cadastro de obra (docs/04 §6 e docs/07). Devolve os erros por campo, com as
/// chaves do contrato da API, para o formulário mostrar cada um no lugar certo.
/// </summary>
public static class ValidacaoObra
{
    public const int TituloMaximo = 300;
    public const int SinopseMaxima = 4000;
    public const int AnoMinimo = -3000; // a Ilíada e a Odisseia cabem
    public const int MaximoCreditos = 50;
    public const int MaximoGeneros = 10;
    public const int MaximoTemporadas = 100;

    public static Dictionary<string, string[]> Validar(NovaObra obra, int anoAtual)
    {
        var erros = new Dictionary<string, List<string>>();
        void Erro(string campo, string mensagem)
        {
            if (!erros.TryGetValue(campo, out var lista))
            {
                erros[campo] = lista = [];
            }

            lista.Add(mensagem);
        }

        if (!Enum.IsDefined(obra.Tipo))
        {
            Erro("tipo", "Escolha o acervo da obra.");
            return Finalizar(erros);
        }

        var titulo = Texto.Limpar(obra.Titulo);
        if (titulo is null) Erro("titulo", "Informe o título.");
        else if (titulo.Length > TituloMaximo) Erro("titulo", $"O título pode ter até {TituloMaximo} caracteres.");

        if (Texto.Limpar(obra.TituloOriginal) is { Length: > TituloMaximo })
            Erro("tituloOriginal", $"O título original pode ter até {TituloMaximo} caracteres.");

        if (obra.Ano is { } ano && (ano == 0 || ano < AnoMinimo || ano > anoAtual + 5))
            Erro("ano", ano == 0 ? "Não existe ano zero: use 1 (d.C.) ou -1 (a.C.)." : $"Informe um ano entre {-AnoMinimo} a.C. e {anoAtual + 5}.");

        if (Texto.Limpar(obra.Sinopse) is { Length: > SinopseMaxima })
            Erro("sinopse", $"A sinopse pode ter até {SinopseMaxima} caracteres.");

        var ehLivro = obra.Tipo == TipoObra.Livro;
        var ehFilme = obra.Tipo == TipoObra.Filme;
        var ehSerie = obra.Tipo == TipoObra.Serie;

        if (obra.TotalPaginas is { } paginas)
        {
            if (!ehLivro) Erro("totalPaginas", "Número de páginas só vale para livros.");
            else if (paginas is < 1 or > 20000) Erro("totalPaginas", "Informe entre 1 e 20.000 páginas.");
        }

        if (obra.DuracaoMin is { } duracao)
        {
            if (!ehFilme) Erro("duracaoMin", "Duração em minutos só vale para filmes.");
            else if (duracao is < 1 or > 1000) Erro("duracaoMin", "Informe uma duração entre 1 e 1.000 minutos.");
        }

        if (Texto.Limpar(obra.Isbn) is not null)
        {
            if (!ehLivro) Erro("isbn", "ISBN só vale para livros.");
            else if (Isbn.Normalizar(obra.Isbn) is null) Erro("isbn", "ISBN inválido. Confira os dígitos (ISBN-10 ou ISBN-13).");
        }

        if (ehSerie)
        {
            if (obra.SituacaoPublicacao is not { } situacao || !Enum.IsDefined(situacao))
                Erro("situacaoPublicacao", "Informe se a série está em andamento, finalizada, cancelada ou em hiato.");

            ValidarTemporadas(obra.TemporadasOuVazio, Erro);
        }
        else
        {
            if (obra.SituacaoPublicacao is not null) Erro("situacaoPublicacao", "Situação de publicação só vale para séries.");
            if (obra.TemporadasOuVazio.Count > 0) Erro("temporadas", "Temporadas só valem para séries.");
        }

        ValidarCreditos(obra, Erro);

        if (obra.GenerosOuVazio.Distinct().Count() > MaximoGeneros)
            Erro("generos", $"Escolha até {MaximoGeneros} gêneros.");

        return Finalizar(erros);
    }

    private static void ValidarTemporadas(IReadOnlyList<NovaTemporada> temporadas, Action<string, string> erro)
    {
        if (temporadas.Count == 0)
        {
            erro("temporadas", "Informe ao menos uma temporada, com o número de episódios.");
            return;
        }

        if (temporadas.Count > MaximoTemporadas)
        {
            erro("temporadas", $"Uma série pode ter até {MaximoTemporadas} temporadas.");
            return;
        }

        if (temporadas.GroupBy(t => t.Numero).Any(g => g.Count() > 1))
            erro("temporadas", "Há temporadas com o mesmo número.");

        foreach (var t in temporadas.OrderBy(t => t.Numero))
        {
            if (t.Numero < 1) erro("temporadas", "O número da temporada começa em 1.");
            if (t.TotalEpisodios is < 1 or > 2000) erro("temporadas", $"Temporada {t.Numero}: informe entre 1 e 2.000 episódios.");
            if (t.DuracaoMediaEpisodioMin is < 1 or > 600) erro("temporadas", $"Temporada {t.Numero}: a duração média vai de 1 a 600 minutos.");
            if (Texto.Limpar(t.Titulo) is { Length: > TituloMaximo }) erro("temporadas", $"Temporada {t.Numero}: título longo demais.");
        }
    }

    private static void ValidarCreditos(NovaObra obra, Action<string, string> erro)
    {
        var creditos = obra.CreditosOuVazio;
        if (creditos.Count > MaximoCreditos)
        {
            erro("creditos", $"Informe até {MaximoCreditos} créditos.");
            return;
        }

        var papeis = Acervo.De(obra.Tipo).PapeisCredito;
        foreach (var credito in creditos)
        {
            var nome = Texto.Limpar(credito.Nome);
            if (nome is null) erro("creditos", "Todo crédito precisa de um nome.");
            else if (nome.Length > Pessoa.NomeMaximo) erro("creditos", $"Nome longo demais: {nome[..30]}…");

            if (!papeis.Contains(credito.Papel)) erro("creditos", "Papel não disponível para este acervo.");
        }
    }

    private static Dictionary<string, string[]> Finalizar(Dictionary<string, List<string>> erros) =>
        erros.ToDictionary(e => e.Key, e => e.Value.Distinct().ToArray());
}
