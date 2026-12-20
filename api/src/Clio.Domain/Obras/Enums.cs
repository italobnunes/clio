namespace Clio.Domain.Obras;

/// <summary>Situação de publicação de obras seriadas (docs/07). Base da marca "em dia".</summary>
public enum SituacaoPublicacao
{
    EmAndamento = 1,
    Finalizada = 2,
    Cancelada = 3,
    Hiato = 4,
}

/// <summary>
/// Obras criadas por usuário nascem pendentes e só quem criou as vê até serem validadas
/// (docs/04 §6, D14). Pendentes não pontuam em ranking público.
/// </summary>
public enum StatusValidacao
{
    Validada = 1,
    Pendente = 2,
    Rejeitada = 3,
}

/// <summary>Origem de um identificador externo. Lista aberta (TMDB, Google Books… na entrega 1.10).</summary>
public enum FonteExterna
{
    Isbn = 1,
    Tmdb = 2,
    GoogleBooks = 3,
    OpenLibrary = 4,
}
