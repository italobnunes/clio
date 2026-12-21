using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Clio.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Clio.Api.IntegrationTests.Apoio;

namespace Clio.Api.IntegrationTests;

/// <summary>Perfil, configurações da conta, exportar dados e excluir conta (entrega 1.12).</summary>
public sealed partial class ContaTests(ClioApiFactory factory) : IClassFixture<ClioApiFactory>
{
    private static Uri U(string caminho) => new(caminho, UriKind.Relative);

    private static async Task<JsonElement> Conta(HttpClient client) => await (await client.GetAsync(U("/v1/eu/conta"), Ct)).LerJsonAsync();

    private static async Task<string> Email(HttpClient client) => (await Conta(client)).GetProperty("email").GetString()!;

    private Task<HttpResponseMessage> Entrar(string email, string senha) =>
        factory.CreateClient().PostAsJsonAsync(U("/v1/auth/entrar"), new { email, senha }, Ct);

    /// <summary>Conta criada pelo Google: sem senha.</summary>
    private async Task<(HttpClient Client, string Email)> ClienteGoogleAsync()
    {
        var email = $"google-{Guid.NewGuid():N}@teste.clio";
        var client = factory.CreateClient();
        var tokens = await (await client.PostAsJsonAsync(U("/v1/auth/google"),
            new { idToken = factory.Google.RegistrarToken(email, "Aspásia"), declaraMaiorDe16 = true, aceitaTermos = true }, Ct)).LerJsonAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.GetProperty("tokenAcesso").GetString());
        return (client, email);
    }

    private static async Task AssertErroEm(HttpResponseMessage resposta, string campo)
    {
        var problema = await resposta.LerJsonAsync(HttpStatusCode.BadRequest);
        Assert.True(problema.GetProperty("errors").TryGetProperty(campo, out _), $"Esperava erro em '{campo}'.");
    }

    // ---------- Perfil ----------

    [Fact]
    public async Task Perfil_TrocaNomeEFuso_EValidaOsDois()
    {
        var client = await factory.ClienteAutenticadoAsync("Hipátia");

        var conta = await Conta(client);
        Assert.Equal("Hipátia", conta.GetProperty("nomeExibicao").GetString());
        Assert.True(conta.GetProperty("temSenha").GetBoolean());
        Assert.Empty(conta.GetProperty("logins").EnumerateArray());

        var atualizada = await (await client.PutAsJsonAsync(U("/v1/eu/perfil"),
            new { nomeExibicao = "  Hipátia   de Alexandria ", fusoHorario = "Europe/Lisbon" }, Ct)).LerJsonAsync();
        Assert.Equal("Hipátia de Alexandria", atualizada.GetProperty("nomeExibicao").GetString());
        Assert.Equal("Europe/Lisbon", atualizada.GetProperty("fusoHorario").GetString());

        // Só o nome: o fuso fica.
        var soNome = await (await client.PutAsJsonAsync(U("/v1/eu/perfil"), new { nomeExibicao = "Hipátia" }, Ct)).LerJsonAsync();
        Assert.Equal("Europe/Lisbon", soNome.GetProperty("fusoHorario").GetString());

        await AssertErroEm(await client.PutAsJsonAsync(U("/v1/eu/perfil"), new { fusoHorario = "Atlantida/Capital" }, Ct), "fusoHorario");
        await AssertErroEm(await client.PutAsJsonAsync(U("/v1/eu/perfil"), new { fusoHorario = "E. South America Standard Time" }, Ct), "fusoHorario");
        await AssertErroEm(await client.PutAsJsonAsync(U("/v1/eu/perfil"), new { nomeExibicao = "   " }, Ct), "nomeExibicao");

        var eu = await (await client.GetAsync(U("/v1/eu"), Ct)).LerJsonAsync();
        Assert.Equal("Hipátia", eu.GetProperty("nomeExibicao").GetString());
        Assert.Equal("Europe/Lisbon", eu.GetProperty("fusoHorario").GetString());
    }

    // ---------- Senha ----------

    [Fact]
    public async Task Senha_ExigeAAtual_EncerraAsOutrasSessoes()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var email = await Email(client);
        var outraSessao = await (await Entrar(email, SenhaPadrao)).LerJsonAsync();

        await AssertErroEm(await client.PutAsJsonAsync(U("/v1/eu/senha"), new { senhaAtual = "errada-errada", novaSenha = "nova-senha-longa" }, Ct), "senhaAtual");
        await AssertErroEm(await client.PutAsJsonAsync(U("/v1/eu/senha"), new { senhaAtual = SenhaPadrao, novaSenha = "curta" }, Ct), "novaSenha");

        var tokens = await (await client.PutAsJsonAsync(U("/v1/eu/senha"), new { senhaAtual = SenhaPadrao, novaSenha = "nova-senha-longa" }, Ct)).LerJsonAsync();
        Assert.False(string.IsNullOrEmpty(tokens.GetProperty("tokenRenovacao").GetString()));

        Assert.Equal(HttpStatusCode.Unauthorized, (await Entrar(email, SenhaPadrao)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Entrar(email, "nova-senha-longa")).StatusCode);

        // A sessão antiga não renova mais; a nova, sim.
        var renovarAntiga = await factory.CreateClient().PostAsJsonAsync(U("/v1/auth/renovar"),
            new { tokenRenovacao = outraSessao.GetProperty("tokenRenovacao").GetString() }, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, renovarAntiga.StatusCode);
        var renovarNova = await factory.CreateClient().PostAsJsonAsync(U("/v1/auth/renovar"),
            new { tokenRenovacao = tokens.GetProperty("tokenRenovacao").GetString() }, Ct);
        Assert.Equal(HttpStatusCode.OK, renovarNova.StatusCode);
    }

    [Fact]
    public async Task Senha_ContaSemSenha_CriaUmaSemPedirAAtual()
    {
        var (client, email) = await ClienteGoogleAsync();
        Assert.False((await Conta(client)).GetProperty("temSenha").GetBoolean());

        await (await client.PutAsJsonAsync(U("/v1/eu/senha"), new { novaSenha = "senha-criada-agora" }, Ct)).LerJsonAsync();

        Assert.True((await Conta(client)).GetProperty("temSenha").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await Entrar(email, "senha-criada-agora")).StatusCode);
    }

    // ---------- E-mail ----------

    [GeneratedRegex(@"/confirmar-novo-email\?u=(?<u>[0-9a-f-]{36})&e=(?<e>[^&\s]+)&t=(?<t>[A-Za-z0-9_-]+)")]
    private static partial Regex RegexTrocaEmail();

    [Fact]
    public async Task Email_TrocaSoDepoisDeConfirmarONovo_EAvisaOAntigo()
    {
        var client = await factory.ClienteAutenticadoAsync("Safo");
        var antigo = await Email(client);
        var novo = $"novo-{Guid.NewGuid():N}@teste.clio";

        await AssertErroEm(await client.PostAsJsonAsync(U("/v1/eu/email"), new { novoEmail = novo, senha = "errada-errada" }, Ct), "senha");
        await AssertErroEm(await client.PostAsJsonAsync(U("/v1/eu/email"), new { novoEmail = "nao-e-email", senha = SenhaPadrao }, Ct), "novoEmail");
        await AssertErroEm(await client.PostAsJsonAsync(U("/v1/eu/email"), new { novoEmail = antigo, senha = SenhaPadrao }, Ct), "novoEmail");

        var pedido = await client.PostAsJsonAsync(U("/v1/eu/email"), new { novoEmail = novo, senha = SenhaPadrao }, Ct);
        Assert.Equal(HttpStatusCode.Accepted, pedido.StatusCode);

        Assert.Contains(novo, factory.Emails.Ultima(antigo).Texto, StringComparison.Ordinal);
        Assert.Equal(antigo, await Email(client)); // nada muda antes de confirmar

        var m = RegexTrocaEmail().Match(factory.Emails.Ultima(novo).Texto);
        Assert.True(m.Success);
        var confirmar = new { usuarioId = m.Groups["u"].Value, novoEmail = Uri.UnescapeDataString(m.Groups["e"].Value), token = m.Groups["t"].Value };

        Assert.Equal(HttpStatusCode.BadRequest, (await factory.CreateClient().PostAsJsonAsync(U("/v1/auth/email/confirmar"),
            confirmar with { novoEmail = $"outro-{Guid.NewGuid():N}@teste.clio" }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await factory.CreateClient().PostAsJsonAsync(U("/v1/auth/email/confirmar"), confirmar, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await factory.CreateClient().PostAsJsonAsync(U("/v1/auth/email/confirmar"), confirmar, Ct)).StatusCode);

        Assert.Equal(novo, await Email(client));
        Assert.Equal(HttpStatusCode.OK, (await Entrar(novo, SenhaPadrao)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Entrar(antigo, SenhaPadrao)).StatusCode);
    }

    [Fact]
    public async Task Email_JaEmUso_NaoRevelaNada_EAvisaODono()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var outra = await factory.ClienteAutenticadoAsync();
        var emailDaOutra = await Email(outra);
        var antes = factory.Emails.Para(emailDaOutra).Count;

        var pedido = await client.PostAsJsonAsync(U("/v1/eu/email"), new { novoEmail = emailDaOutra, senha = SenhaPadrao }, Ct);

        Assert.Equal(HttpStatusCode.Accepted, pedido.StatusCode);
        Assert.Equal(antes + 1, factory.Emails.Para(emailDaOutra).Count);
        Assert.Contains("já pertence", factory.Emails.Ultima(emailDaOutra).Texto, StringComparison.Ordinal);
        Assert.DoesNotMatch(RegexTrocaEmail(), factory.Emails.Ultima(emailDaOutra).Texto);
    }

    // ---------- Logins vinculados ----------

    [Fact]
    public async Task Logins_VinculaEDesvinculaGoogle()
    {
        var client = await factory.ClienteAutenticadoAsync();
        var email = await Email(client);
        var tokenGoogle = factory.Google.RegistrarToken($"g-{Guid.NewGuid():N}@gmail.test", "Safo");

        var vinculada = await (await client.PostAsJsonAsync(U("/v1/eu/logins/google"), new { idToken = tokenGoogle }, Ct)).LerJsonAsync();
        Assert.Equal(["google"], vinculada.GetProperty("logins").EnumerateArray().Select(l => l.GetString()));

        // O Google vinculado entra na mesma conta.
        var entrada = await (await factory.CreateClient().PostAsJsonAsync(U("/v1/auth/google"),
            new { idToken = tokenGoogle, declaraMaiorDe16 = true, aceitaTermos = true }, Ct)).LerJsonAsync();
        var clienteGoogle = factory.CreateClient();
        clienteGoogle.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", entrada.GetProperty("tokenAcesso").GetString());
        Assert.Equal(email, await Email(clienteGoogle));

        // Outra conta não pode vincular o mesmo Google.
        var outra = await factory.ClienteAutenticadoAsync();
        await AssertErroEm(await outra.PostAsJsonAsync(U("/v1/eu/logins/google"), new { idToken = tokenGoogle }, Ct), "idToken");
        await AssertErroEm(await outra.PostAsJsonAsync(U("/v1/eu/logins/google"), new { idToken = "token-falso" }, Ct), "idToken");

        var desvinculada = await (await client.DeleteAsync(U("/v1/eu/logins/google"), Ct)).LerJsonAsync();
        Assert.Empty(desvinculada.GetProperty("logins").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync(U("/v1/eu/logins/google"), Ct)).StatusCode);
    }

    // ---------- Exportação ----------

    private static async Task<(string ObraId, string RegistroId)> Biblioteca(HttpClient client, string titulo)
    {
        var obra = await (await client.PostAsJsonAsync(U("/v1/obras"),
            new { tipo = "livro", titulo, totalPaginas = 300, ignorarSemelhantes = true }, Ct)).LerJsonAsync(HttpStatusCode.Created);
        var obraId = obra.GetProperty("id").GetString()!;
        var registro = await (await client.PostAsJsonAsync(U("/v1/registros"),
            new { obraId, status = "concluido", data = new { valor = "2025-03-10" } }, Ct)).LerJsonAsync(HttpStatusCode.Created);
        var registroId = registro.GetProperty("id").GetString()!;
        await (await client.PostAsJsonAsync(U($"/v1/registros/{registroId}/anotacoes"),
            new { tipo = "final", texto = "Um verso, \"entre aspas\", e uma vírgula." }, Ct)).LerJsonAsync(HttpStatusCode.Created);
        return (obraId, registroId);
    }

    private static string LerEntrada(ZipArchive zip, string nome)
    {
        using var leitor = new StreamReader(zip.GetEntry(nome)!.Open(), Encoding.UTF8);
        return leitor.ReadToEnd();
    }

    [Fact]
    public async Task Exportacao_GeraZipComJsonECsv_SoParaADona()
    {
        var client = await factory.ClienteAutenticadoAsync("Hipátia");
        var email = await Email(client);
        await Biblioteca(client, "Elementos de Euclides");
        var ano = DateTime.UtcNow.Year;
        await (await client.PutAsJsonAsync(U($"/v1/metas/{ano}/livro"), new { alvo = 12 }, Ct)).LerJsonAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await client.GetAsync(U("/v1/eu/exportacoes/ultima"), Ct)).StatusCode);

        var pedido = await (await client.PostAsync(U("/v1/eu/exportacoes"), null, Ct)).LerJsonAsync(HttpStatusCode.Accepted);
        var id = pedido.GetProperty("id").GetString();
        Assert.False(pedido.GetProperty("pronta").GetBoolean());

        // Pedir de novo enquanto prepara devolve o mesmo pedido.
        var repetido = await (await client.PostAsync(U("/v1/eu/exportacoes"), null, Ct)).LerJsonAsync(HttpStatusCode.Accepted);
        Assert.Equal(id, repetido.GetProperty("id").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(U($"/v1/eu/exportacoes/{id}/arquivo"), Ct)).StatusCode);

        await factory.Jobs.ExecutarAsync();

        var ultima = await (await client.GetAsync(U("/v1/eu/exportacoes/ultima"), Ct)).LerJsonAsync();
        Assert.True(ultima.GetProperty("pronta").GetBoolean());
        Assert.True(ultima.GetProperty("expiraEm").GetDateTimeOffset() > DateTimeOffset.UtcNow.AddDays(6));
        Assert.Contains($"/configuracoes/exportacao/{id}", factory.Emails.Ultima(email).Texto, StringComparison.Ordinal);

        var arquivo = await client.GetAsync(U($"/v1/eu/exportacoes/{id}/arquivo"), Ct);
        Assert.Equal(HttpStatusCode.OK, arquivo.StatusCode);
        Assert.Equal("application/zip", arquivo.Content.Headers.ContentType?.MediaType);

        using var zip = new ZipArchive(await arquivo.Content.ReadAsStreamAsync(Ct));
        Assert.Equal(["anotacoes.csv", "ciclos.csv", "clio.json", "metas.csv", "registros.csv"], zip.Entries.Select(e => e.FullName).Order());

        using var json = JsonDocument.Parse(LerEntrada(zip, "clio.json"));
        var raiz = json.RootElement;
        Assert.Equal(email, raiz.GetProperty("conta").GetProperty("email").GetString());
        var registro = Assert.Single(raiz.GetProperty("registros").EnumerateArray());
        Assert.Equal("Elementos de Euclides", registro.GetProperty("obra").GetProperty("titulo").GetString());
        Assert.Equal("concluido", registro.GetProperty("status").GetString());
        Assert.Equal("2025-03-10", Assert.Single(registro.GetProperty("ciclos").EnumerateArray()).GetProperty("fim").GetString());
        Assert.Equal("Um verso, \"entre aspas\", e uma vírgula.",
            Assert.Single(registro.GetProperty("anotacoes").EnumerateArray()).GetProperty("texto").GetString());
        Assert.Equal(12, Assert.Single(raiz.GetProperty("metas").EnumerateArray()).GetProperty("alvo").GetInt32());
        Assert.Single(raiz.GetProperty("obrasCadastradas").EnumerateArray());

        var registrosCsv = LerEntrada(zip, "registros.csv").Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.StartsWith("obra,tipo,", registrosCsv[0], StringComparison.Ordinal);
        Assert.StartsWith("Elementos de Euclides,livro,", registrosCsv[1], StringComparison.Ordinal);
        Assert.Contains("\"Um verso, \"\"entre aspas\"\", e uma vírgula.\"", LerEntrada(zip, "anotacoes.csv"), StringComparison.Ordinal);
        Assert.Contains($"{ano},livro,12", LerEntrada(zip, "metas.csv"), StringComparison.Ordinal);

        // Outra conta não baixa.
        var outra = await factory.ClienteAutenticadoAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await outra.GetAsync(U($"/v1/eu/exportacoes/{id}/arquivo"), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(U($"/v1/eu/exportacoes/{id}/arquivo"), Ct)).StatusCode);
    }

    // ---------- Exclusão ----------

    [Fact]
    public async Task Exclusao_BloqueiaNaHora_EOJobApagaOsDadosPessoais()
    {
        var client = await factory.ClienteAutenticadoAsync("Aspásia");
        var email = await Email(client);
        var usuarioId = Guid.Parse((await (await client.GetAsync(U("/v1/eu"), Ct)).LerJsonAsync()).GetProperty("id").GetString()!);
        var (obraId, _) = await Biblioteca(client, $"Obra pendente {Guid.NewGuid():N}");
        await (await client.PutAsJsonAsync(U($"/v1/metas/{DateTime.UtcNow.Year}/filme"), new { alvo = 3 }, Ct)).LerJsonAsync();
        await (await client.PostAsync(U("/v1/eu/exportacoes"), null, Ct)).LerJsonAsync(HttpStatusCode.Accepted);
        await factory.Jobs.ExecutarAsync();
        factory.Armazenamento.Colocar($"{ArmazenamentoFake.Base}avatares/{usuarioId}/v1/256.webp", [1, 2, 3], "image/webp");
        factory.Armazenamento.Colocar($"{ArmazenamentoFake.Base}capas/{obraId}/v1/256.webp", [1, 2, 3], "image/webp");
        var sessao = await (await Entrar(email, SenhaPadrao)).LerJsonAsync();

        await AssertErroEm(await client.PostAsJsonAsync(U("/v1/eu/exclusao"), new { senha = "errada-errada" }, Ct), "senha");
        Assert.Equal(0, factory.Jobs.Pendentes);

        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsJsonAsync(U("/v1/eu/exclusao"), new { senha = SenhaPadrao }, Ct)).StatusCode);

        // Antes do job: ninguém entra, nem renova sessão, nem destrava redefinindo a senha.
        Assert.Equal(HttpStatusCode.Forbidden, (await Entrar(email, SenhaPadrao)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().PostAsJsonAsync(U("/v1/auth/renovar"),
            new { tokenRenovacao = sessao.GetProperty("tokenRenovacao").GetString() }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await factory.CreateClient().PostAsJsonAsync(U("/v1/auth/senha/esqueci"), new { email }, Ct)).StatusCode);
        var (_, u, t) = factory.Emails.LinkDoUltimo(email);
        Assert.Equal(HttpStatusCode.NoContent, (await factory.CreateClient().PostAsJsonAsync(U("/v1/auth/senha/redefinir"),
            new { usuarioId = u, token = t, novaSenha = "tentando-voltar" }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Entrar(email, "tentando-voltar")).StatusCode);

        await factory.Jobs.ExecutarAsync();

        await using (var escopo = factory.Services.CreateAsyncScope())
        {
            var db = escopo.ServiceProvider.GetRequiredService<ClioDbContext>();
            Assert.False(await db.Users.AnyAsync(u => u.Id == usuarioId, Ct));
            Assert.False(await db.Perfis.AnyAsync(p => p.UsuarioId == usuarioId, Ct));
            Assert.False(await db.Metas.AnyAsync(m => m.UsuarioId == usuarioId, Ct));
            Assert.False(await db.Exportacoes.AnyAsync(e => e.UsuarioId == usuarioId, Ct));
            Assert.False(await db.Set<Clio.Domain.Biblioteca.Registro>().AnyAsync(r => r.UsuarioId == usuarioId, Ct));
            Assert.False(await db.Obras.AnyAsync(o => o.Id == Guid.Parse(obraId), Ct)); // pendente: só ela via
            Assert.False(await db.Set<Microsoft.AspNetCore.Identity.IdentityUserLogin<Guid>>().AnyAsync(l => l.UserId == usuarioId, Ct));
        }

        Assert.DoesNotContain(factory.Armazenamento.Chaves, c => c.Contains(usuarioId.ToString(), StringComparison.Ordinal) || c.Contains(obraId, StringComparison.Ordinal));
        Assert.Contains("excluída", factory.Emails.Ultima(email).Assunto, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Entrar(email, SenhaPadrao)).StatusCode);

        // O e-mail fica livre para uma conta nova.
        var recadastro = await factory.CreateClient().PostAsJsonAsync(U("/v1/auth/cadastro"),
            new { email, senha = SenhaPadrao, nomeExibicao = "De volta", declaraMaiorDe16 = true, aceitaTermos = true }, Ct);
        Assert.Equal(HttpStatusCode.Accepted, recadastro.StatusCode);
    }

    [Fact]
    public async Task Exclusao_SemSenha_PedeConfirmacaoPorEmail_EMantemObrasValidadas()
    {
        var (client, email) = await ClienteGoogleAsync();

        // Uma obra cadastrada por ela e já validada continua no catálogo, sem autoria.
        var obra = await (await client.PostAsJsonAsync(U("/v1/obras"),
            new { tipo = "filme", titulo = $"Filme validado {Guid.NewGuid():N}", duracaoMin = 90, ignorarSemelhantes = true }, Ct)).LerJsonAsync(HttpStatusCode.Created);
        var obraId = Guid.Parse(obra.GetProperty("id").GetString()!);
        await using (var escopo = factory.Services.CreateAsyncScope())
        {
            var db = escopo.ServiceProvider.GetRequiredService<ClioDbContext>();
            await db.Database.ExecuteSqlAsync($"update obras set status_validacao = 'validada' where id = {obraId}", Ct);
        }

        // O pedido só manda o link: a sessão aberta não basta, nada é bloqueado nem enfileirado.
        var jobsAntes = factory.Jobs.Pendentes;
        var pedido = await (await client.PostAsJsonAsync(U("/v1/eu/exclusao"), new { }, Ct)).LerJsonAsync(HttpStatusCode.Accepted);
        Assert.True(pedido.GetProperty("confirmacaoPorEmail").GetBoolean());
        Assert.Equal(jobsAntes, factory.Jobs.Pendentes);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(U("/v1/eu/conta"), Ct)).StatusCode);

        var (caminho, u, t) = factory.Emails.LinkDoUltimo(email);
        Assert.Equal("/confirmar-exclusao", caminho);
        Assert.Contains("exclusão", factory.Emails.Ultima(email).Assunto, StringComparison.Ordinal);

        var anonimo = factory.CreateClient();
        var invalido = await anonimo.PostAsJsonAsync(U("/v1/auth/exclusao/confirmar"), new { usuarioId = u, token = t + "x" }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsJsonAsync(U("/v1/eu/exclusao"), new { }, Ct)).StatusCode);
        Assert.Equal(jobsAntes, factory.Jobs.Pendentes);

        // O link (do primeiro pedido, ainda válido) confirma; abrir de novo não enfileira outra vez.
        Assert.Equal(HttpStatusCode.NoContent, (await anonimo.PostAsJsonAsync(U("/v1/auth/exclusao/confirmar"), new { usuarioId = u, token = t }, Ct)).StatusCode);
        Assert.Equal(jobsAntes + 1, factory.Jobs.Pendentes);
        Assert.Equal(HttpStatusCode.NoContent, (await anonimo.PostAsJsonAsync(U("/v1/auth/exclusao/confirmar"), new { usuarioId = u, token = t }, Ct)).StatusCode);
        Assert.Equal(jobsAntes + 1, factory.Jobs.Pendentes);

        await factory.Jobs.ExecutarAsync();

        await using (var escopo = factory.Services.CreateAsyncScope())
        {
            var db = escopo.ServiceProvider.GetRequiredService<ClioDbContext>();
            Assert.False(await db.Users.AnyAsync(x => x.Id == u, Ct));
            var restante = await db.Obras.AsNoTracking().SingleAsync(o => o.Id == obraId, Ct);
            Assert.Null(restante.CriadaPor);
        }

        // Depois de apagada, o link não serve para nada.
        Assert.Equal(HttpStatusCode.BadRequest, (await anonimo.PostAsJsonAsync(U("/v1/auth/exclusao/confirmar"), new { usuarioId = u, token = t }, Ct)).StatusCode);
    }
}
