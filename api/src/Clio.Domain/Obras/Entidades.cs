using Clio.Domain.Acervos;

namespace Clio.Domain.Obras;

/// <summary>Autor, diretor, criador… Pessoas são compartilhadas entre obras (docs/07).</summary>
public sealed class Pessoa
{
    public const int NomeMaximo = 200;

    private Pessoa() { } // EF Core

    public Guid Id { get; private set; }
    public string Nome { get; private set; } = "";

    /// <summary>Nome em forma comparável (ver <see cref="Texto.Normalizar"/>), para reaproveitar a mesma pessoa.</summary>
    public string NomeNormalizado { get; private set; } = "";

    public static Pessoa Criar(string nome)
    {
        var limpo = Texto.Limpar(nome) ?? throw new ArgumentException("Nome é obrigatório.", nameof(nome));
        return new Pessoa { Id = Guid.CreateVersion7(), Nome = limpo, NomeNormalizado = Texto.Normalizar(limpo) };
    }
}

/// <summary>Gênero da taxonomia do Clio (fixa, semeada pela migração).</summary>
public sealed class Genero
{
    private Genero() { } // EF Core

    public Genero(int id, string slug, string nome)
    {
        Id = id;
        Slug = slug;
        Nome = nome;
    }

    public int Id { get; private set; }
    public string Slug { get; private set; } = "";
    public string Nome { get; private set; } = "";
}

/// <summary>Temporada de uma série: entidade própria para permitir "nova temporada disponível".</summary>
public sealed class Temporada
{
    private Temporada() { } // EF Core

    internal Temporada(int numero, int totalEpisodios, string? titulo, int? duracaoMediaEpisodioMin)
    {
        Numero = numero;
        TotalEpisodios = totalEpisodios;
        Titulo = titulo;
        DuracaoMediaEpisodioMin = duracaoMediaEpisodioMin;
    }

    public int Numero { get; private set; }
    public string? Titulo { get; private set; }
    public int TotalEpisodios { get; private set; }
    public int? DuracaoMediaEpisodioMin { get; private set; }

    /// <summary>Dados novos da fonte. O total de episódios só cresce: diminuir desfaria o progresso de quem já viu.</summary>
    internal void Atualizar(int totalEpisodios, string? titulo, int? duracaoMediaEpisodioMin)
    {
        TotalEpisodios = Math.Max(TotalEpisodios, totalEpisodios);
        Titulo = titulo ?? Titulo;
        DuracaoMediaEpisodioMin = duracaoMediaEpisodioMin ?? DuracaoMediaEpisodioMin;
    }
}

/// <summary>Participação de uma pessoa numa obra, com papel e ordem de exibição.</summary>
public sealed class Credito
{
    private Credito() { } // EF Core

    internal Credito(Pessoa pessoa, PapelCredito papel, int ordem)
    {
        Pessoa = pessoa;
        PessoaId = pessoa.Id;
        Papel = papel;
        Ordem = ordem;
    }

    public Guid PessoaId { get; private set; }
    public Pessoa Pessoa { get; private set; } = null!;
    public PapelCredito Papel { get; private set; }
    public int Ordem { get; private set; }

    internal void Reordenar(int ordem) => Ordem = ordem;
}

/// <summary>Identificador numa fonte externa (ISBN-13, ID do TMDB…). Único por fonte.</summary>
public sealed class IdExterno
{
    private IdExterno() { } // EF Core

    internal IdExterno(FonteExterna fonte, string valor)
    {
        Fonte = fonte;
        Valor = valor;
    }

    public FonteExterna Fonte { get; private set; }
    public string Valor { get; private set; } = "";
}
