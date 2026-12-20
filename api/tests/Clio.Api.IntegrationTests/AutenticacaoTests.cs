using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Clio.Api.IntegrationTests;

public sealed class AutenticacaoTests(ClioApiFactory factory) : IClassFixture<ClioApiFactory>
{
    private const string Senha = "pergaminho-secreto";
    private readonly HttpClient _client = factory.CreateClient();
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string NovoEmail() => $"leitor-{Guid.NewGuid():N}@teste.clio";

    // ---------- Cadastro e confirmação ----------

    [Fact]
    public async Task Cadastro_confirmacao_abre_sessao_e_link_e_de_uso_unico()
    {
        var email = NovoEmail();
        Assert.Equal(HttpStatusCode.Accepted, (await Cadastrar(email)).StatusCode);

        var (caminho, usuarioId, token) = factory.Emails.LinkDoUltimo(email);
        Assert.Equal("/confirmar-email", caminho);

        var confirmacao = await Post("/v1/auth/confirmar-email", new { usuarioId, token });
        Assert.Equal(HttpStatusCode.OK, confirmacao.StatusCode);
        var tokens = await LerTokens(confirmacao);

        var eu = await Eu(tokens.TokenAcesso);
        Assert.Equal(email, eu.GetProperty("email").GetString());
        Assert.Equal("Hipátia de Alexandria", eu.GetProperty("nomeExibicao").GetString());

        var segundaVez = await Post("/v1/auth/confirmar-email", new { usuarioId, token });
        await AssertProblema(segundaVez, HttpStatusCode.BadRequest, "link_invalido");
    }

    [Fact]
    public async Task Cadastro_invalido_retorna_erros_por_campo()
    {
        var resposta = await Post("/v1/auth/cadastro", new
        {
            email = "nao-e-email",
            senha = "curta",
            nomeExibicao = "  ",
            declaraMaiorDe16 = false,
            aceitaTermos = false,
        });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var erros = (await resposta.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("errors");
        foreach (var campo in new[] { "email", "nomeExibicao", "declaraMaiorDe16", "aceitaTermos" })
        {
            Assert.True(erros.TryGetProperty(campo, out _), $"Esperava erro em {campo}");
        }
    }

    [Fact]
    public async Task Senha_curta_e_rejeitada_em_portugues()
    {
        var resposta = await Cadastrar(NovoEmail(), senha: "123456789");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var corpo = await resposta.Content.ReadAsStringAsync(Ct);
        Assert.Contains("pelo menos 10 caracteres", corpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cadastro_com_email_existente_nao_revela_e_avisa_o_dono()
    {
        var email = await CriarContaConfirmada();

        var resposta = await Cadastrar(email);

        Assert.Equal(HttpStatusCode.Accepted, resposta.StatusCode);
        Assert.Equal("Você já tem uma conta no Clio", factory.Emails.Ultima(email).Assunto);
    }

    // ---------- Entrar ----------

    [Fact]
    public async Task Entrar_antes_de_confirmar_retorna_403_e_reenvia_confirmacao()
    {
        var email = NovoEmail();
        await Cadastrar(email);
        var antes = factory.Emails.Para(email).Count;

        var resposta = await Entrar(email, Senha);

        await AssertProblema(resposta, HttpStatusCode.Forbidden, "email_nao_confirmado");
        Assert.Equal(antes + 1, factory.Emails.Para(email).Count);
    }

    [Fact]
    public async Task Entrar_com_senha_errada_retorna_401_e_bloqueia_apos_5_tentativas()
    {
        var email = await CriarContaConfirmada();

        for (var i = 0; i < 4; i++)
        {
            await AssertProblema(await Entrar(email, "senha-errada-123"), HttpStatusCode.Unauthorized, "credenciais_invalidas");
        }

        await AssertProblema(await Entrar(email, "senha-errada-123"), HttpStatusCode.Forbidden, "conta_bloqueada");
        await AssertProblema(await Entrar(email, Senha), HttpStatusCode.Forbidden, "conta_bloqueada");
    }

    [Fact]
    public async Task Entrar_com_email_inexistente_retorna_mesma_mensagem()
    {
        await AssertProblema(await Entrar(NovoEmail(), Senha), HttpStatusCode.Unauthorized, "credenciais_invalidas");
    }

    [Fact]
    public async Task Eu_sem_token_retorna_401()
    {
        var resposta = await _client.GetAsync(new Uri("/v1/eu", UriKind.Relative), Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    // ---------- Sessão ----------

    [Fact]
    public async Task Renovar_rotaciona_e_reuso_derruba_a_familia()
    {
        var tokens = await LerTokens(await Entrar(await CriarContaConfirmada(), Senha));

        var renovada = await Post("/v1/auth/renovar", new { tokenRenovacao = tokens.TokenRenovacao });
        Assert.Equal(HttpStatusCode.OK, renovada.StatusCode);
        var novos = await LerTokens(renovada);
        Assert.NotEqual(tokens.TokenRenovacao, novos.TokenRenovacao);
        await Eu(novos.TokenAcesso);

        // Reapresentar o token antigo (tolerância 0 nos testes) = possível roubo.
        await AssertProblema(await Post("/v1/auth/renovar", new { tokenRenovacao = tokens.TokenRenovacao }),
            HttpStatusCode.Unauthorized, "sessao_expirada");
        await AssertProblema(await Post("/v1/auth/renovar", new { tokenRenovacao = novos.TokenRenovacao }),
            HttpStatusCode.Unauthorized, "sessao_expirada");
    }

    [Fact]
    public async Task Sair_encerra_a_sessao()
    {
        var tokens = await LerTokens(await Entrar(await CriarContaConfirmada(), Senha));

        Assert.Equal(HttpStatusCode.NoContent, (await Post("/v1/auth/sair", new { tokenRenovacao = tokens.TokenRenovacao })).StatusCode);

        await AssertProblema(await Post("/v1/auth/renovar", new { tokenRenovacao = tokens.TokenRenovacao }),
            HttpStatusCode.Unauthorized, "sessao_expirada");
    }

    // ---------- Link mágico ----------

    [Fact]
    public async Task Link_de_acesso_abre_sessao_uma_unica_vez()
    {
        var email = await CriarContaConfirmada();

        Assert.Equal(HttpStatusCode.Accepted, (await Post("/v1/auth/link", new { email })).StatusCode);
        var (caminho, usuarioId, token) = factory.Emails.LinkDoUltimo(email);
        Assert.Equal("/entrar/link", caminho);

        var entrada = await Post("/v1/auth/link/entrar", new { usuarioId, token });
        Assert.Equal(HttpStatusCode.OK, entrada.StatusCode);
        await Eu((await LerTokens(entrada)).TokenAcesso);

        await AssertProblema(await Post("/v1/auth/link/entrar", new { usuarioId, token }),
            HttpStatusCode.BadRequest, "link_invalido");
    }

    [Fact]
    public async Task Link_para_email_sem_conta_responde_202_sem_enviar()
    {
        var email = NovoEmail();

        Assert.Equal(HttpStatusCode.Accepted, (await Post("/v1/auth/link", new { email })).StatusCode);
        Assert.Empty(factory.Emails.Para(email));
    }

    // ---------- Senha ----------

    [Fact]
    public async Task Redefinir_senha_troca_a_senha_e_encerra_as_sessoes()
    {
        var email = await CriarContaConfirmada();
        var sessaoAntiga = await LerTokens(await Entrar(email, Senha));

        Assert.Equal(HttpStatusCode.Accepted, (await Post("/v1/auth/senha/esqueci", new { email })).StatusCode);
        var (caminho, usuarioId, token) = factory.Emails.LinkDoUltimo(email);
        Assert.Equal("/redefinir-senha", caminho);

        const string novaSenha = "nova-senha-do-museion";
        Assert.Equal(HttpStatusCode.NoContent,
            (await Post("/v1/auth/senha/redefinir", new { usuarioId, token, novaSenha })).StatusCode);

        await AssertProblema(await Post("/v1/auth/renovar", new { tokenRenovacao = sessaoAntiga.TokenRenovacao }),
            HttpStatusCode.Unauthorized, "sessao_expirada");
        await AssertProblema(await Entrar(email, Senha), HttpStatusCode.Unauthorized, "credenciais_invalidas");
        Assert.Equal(HttpStatusCode.OK, (await Entrar(email, novaSenha)).StatusCode);
    }

    // ---------- Google ----------

    [Fact]
    public async Task Google_conta_nova_exige_termos_e_depois_entra_direto()
    {
        var email = NovoEmail();
        var idToken = factory.Google.RegistrarToken(email, "Heródoto");

        await AssertProblema(await Post("/v1/auth/google", new { idToken, declaraMaiorDe16 = false, aceitaTermos = false }),
            HttpStatusCode.UnprocessableEntity, "termos_necessarios");

        var criada = await Post("/v1/auth/google", new { idToken, declaraMaiorDe16 = true, aceitaTermos = true });
        Assert.Equal(HttpStatusCode.OK, criada.StatusCode);
        Assert.Equal("Heródoto", (await Eu((await LerTokens(criada)).TokenAcesso)).GetProperty("nomeExibicao").GetString());

        var deNovo = await Post("/v1/auth/google", new { idToken, declaraMaiorDe16 = false, aceitaTermos = false });
        Assert.Equal(HttpStatusCode.OK, deNovo.StatusCode);
    }

    [Fact]
    public async Task Google_vincula_conta_existente_pelo_email_verificado()
    {
        var email = await CriarContaConfirmada();
        var idToken = factory.Google.RegistrarToken(email, "Outro Nome");

        var resposta = await Post("/v1/auth/google", new { idToken, declaraMaiorDe16 = false, aceitaTermos = false });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("Hipátia de Alexandria", (await Eu((await LerTokens(resposta)).TokenAcesso)).GetProperty("nomeExibicao").GetString());
    }

    [Fact]
    public async Task Google_com_email_nao_verificado_e_recusado()
    {
        var idToken = factory.Google.RegistrarToken(NovoEmail(), "Anônimo", emailVerificado: false);

        await AssertProblema(await Post("/v1/auth/google", new { idToken, declaraMaiorDe16 = true, aceitaTermos = true }),
            HttpStatusCode.Unauthorized, "credenciais_invalidas");
    }

    // ---------- Apoio ----------

    private sealed record Tokens(string TokenAcesso, string TokenRenovacao);

    private Task<HttpResponseMessage> Post(string caminho, object corpo) =>
        _client.PostAsJsonAsync(new Uri(caminho, UriKind.Relative), corpo, Ct);

    private Task<HttpResponseMessage> Cadastrar(string email, string senha = Senha) =>
        Post("/v1/auth/cadastro", new
        {
            email,
            senha,
            nomeExibicao = "Hipátia de Alexandria",
            declaraMaiorDe16 = true,
            aceitaTermos = true,
        });

    private Task<HttpResponseMessage> Entrar(string email, string senha) =>
        Post("/v1/auth/entrar", new { email, senha });

    private async Task<string> CriarContaConfirmada()
    {
        var email = NovoEmail();
        Assert.Equal(HttpStatusCode.Accepted, (await Cadastrar(email)).StatusCode);
        var (_, usuarioId, token) = factory.Emails.LinkDoUltimo(email);
        Assert.Equal(HttpStatusCode.OK, (await Post("/v1/auth/confirmar-email", new { usuarioId, token })).StatusCode);
        return email;
    }

    private static async Task<Tokens> LerTokens(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<Tokens>(Ct))!;
    }

    private async Task<JsonElement> Eu(string tokenAcesso)
    {
        using var requisicao = new HttpRequestMessage(HttpMethod.Get, new Uri("/v1/eu", UriKind.Relative));
        requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokenAcesso);
        var resposta = await _client.SendAsync(requisicao, Ct);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return await resposta.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private static async Task AssertProblema(HttpResponseMessage resposta, HttpStatusCode status, string codigo)
    {
        Assert.Equal(status, resposta.StatusCode);
        var corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(codigo, corpo.GetProperty("codigo").GetString());
    }
}
