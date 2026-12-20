using Clio.Domain.Obras;

namespace Clio.Domain.Tests.Obras;

public sealed class IsbnTests
{
    [Theory]
    [InlineData("978-85-359-0277-8", "9788535902778")] // ISBN-13 com hífens
    [InlineData("9788535902778", "9788535902778")]
    [InlineData("0-306-40615-2", "9780306406157")] // ISBN-10 convertido
    [InlineData("080442957X", "9780804429573")] // ISBN-10 com dígito X
    public void Normaliza_para_isbn13(string entrada, string esperado)
    {
        Assert.Equal(esperado, Isbn.Normalizar(entrada));
    }

    [Theory]
    [InlineData("978-85-359-0277-1")] // dígito verificador errado
    [InlineData("0-306-40615-3")]
    [InlineData("123")]
    [InlineData("abcdefghij")]
    [InlineData("")]
    [InlineData(null)]
    public void Invalido_vira_null(string? entrada)
    {
        Assert.Null(Isbn.Normalizar(entrada));
    }
}
