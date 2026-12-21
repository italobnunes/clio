using System.Net.Mail;
using Clio.Domain.Contas;
using Clio.Infrastructure.Email;
using Clio.Infrastructure.Identity;
using Clio.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Clio.Infrastructure.Autenticacao;

public enum FalhaAutenticacao
{
    DadosInvalidos,
    CredenciaisInvalidas,
    EmailNaoConfirmado,
    ContaBloqueada,
    LinkInvalido,
    TermosNecessarios,
    LoginExternoIndisponivel,
}

public sealed record ResultadoAutenticacao(
    ParDeTokens? Tokens = null,
    FalhaAutenticacao? Falha = null,
    IReadOnlyDictionary<string, string[]>? Erros = null)
{
    public bool Sucesso => Falha is null;

    public static ResultadoAutenticacao Ok(ParDeTokens? tokens = null) => new(tokens);
    public static ResultadoAutenticacao Falhou(FalhaAutenticacao falha) => new(Falha: falha);
    public static ResultadoAutenticacao Invalido(IReadOnlyDictionary<string, string[]> erros) =>
        new(Falha: FalhaAutenticacao.DadosInvalidos, Erros: erros);
}

public sealed record DadosCadastro(string Email, string Senha, string NomeExibicao, bool DeclaraMaiorDe16, bool AceitaTermos);

public sealed record DadosLoginGoogle(string IdToken, bool DeclaraMaiorDe16, bool AceitaTermos);

/// <summary>
/// Fluxos de conta. Regras de privacidade: pedidos por e-mail (link, recuperação, reenvio,
/// cadastro duplicado) sempre "dão certo" para quem chama, para não revelar quais e-mails têm conta.
/// </summary>
public sealed partial class ServicoAutenticacao(
    UserManager<Usuario> usuarios,
    ClioDbContext db,
    ServicoTokens tokens,
    IEnviadorEmail email,
    IValidadorTokenGoogle google,
    IOptions<OpcoesAutenticacao> opcoes,
    TimeProvider relogio,
    ILogger<ServicoAutenticacao> logger)
{
    private readonly OpcoesAutenticacao _opcoes = opcoes.Value;

    public async Task<ResultadoAutenticacao> CadastrarAsync(DadosCadastro dados, CancellationToken ct)
    {
        var erros = new Dictionary<string, string[]>();
        var emailNormalizado = (dados.Email ?? "").Trim();
        var nome = Perfil.NormalizarNome(dados.NomeExibicao);

        if (!EmailValido(emailNormalizado)) erros["email"] = ["Informe um e-mail válido."];
        if (nome.Length == 0) erros["nomeExibicao"] = ["Informe como quer ser chamado."];
        if (!dados.DeclaraMaiorDe16) erros["declaraMaiorDe16"] = ["O Clio é para pessoas com 16 anos ou mais."];
        if (!dados.AceitaTermos) erros["aceitaTermos"] = ["É preciso aceitar os termos de uso e a política de privacidade."];

        var errosSenha = await ValidarSenhaAsync(dados.Senha);
        if (errosSenha.Length > 0) erros["senha"] = errosSenha;

        if (erros.Count > 0)
        {
            return ResultadoAutenticacao.Invalido(erros);
        }

        var existente = await usuarios.FindByEmailAsync(emailNormalizado);
        if (existente is not null)
        {
            // Não revela que a conta existe: avisa o dono por e-mail.
            if (existente.EmailConfirmed)
            {
                await EnviarAsync(ModelosEmail.ContaJaExiste(emailNormalizado, Link("/entrar"), Link("/recuperar-senha")), ct);
            }
            else
            {
                await EnviarConfirmacaoAsync(existente, ct);
            }

            return ResultadoAutenticacao.Ok();
        }

        await using var transacao = await db.Database.BeginTransactionAsync(ct);
        var usuario = new Usuario { Id = Guid.CreateVersion7(), UserName = emailNormalizado, Email = emailNormalizado, CriadoEm = relogio.GetUtcNow() };
        var criacao = await usuarios.CreateAsync(usuario, dados.Senha);
        if (!criacao.Succeeded)
        {
            return ResultadoAutenticacao.Invalido(new Dictionary<string, string[]>
            {
                ["senha"] = [.. criacao.Errors.Select(e => e.Description)],
            });
        }

        db.Perfis.Add(Perfil.Criar(usuario.Id, nome, relogio.GetUtcNow()));
        await db.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);

        await EnviarConfirmacaoAsync(usuario, ct);
        return ResultadoAutenticacao.Ok();
    }

    public async Task ReenviarConfirmacaoAsync(string emailInformado, CancellationToken ct)
    {
        var usuario = await usuarios.FindByEmailAsync((emailInformado ?? "").Trim());
        if (usuario is { EmailConfirmed: false })
        {
            await EnviarConfirmacaoAsync(usuario, ct);
        }
    }

    /// <summary>Confirma o e-mail e já abre a sessão (o usuário provou ser dono do e-mail).</summary>
    public async Task<ResultadoAutenticacao> ConfirmarEmailAsync(Guid usuarioId, string tokenCodificado, string? userAgent, CancellationToken ct)
    {
        var usuario = await usuarios.FindByIdAsync(usuarioId.ToString());
        var token = CodificacaoToken.Decodificar(tokenCodificado);
        if (usuario is null || token is null)
        {
            return ResultadoAutenticacao.Falhou(FalhaAutenticacao.LinkInvalido);
        }

        // Já confirmado: o link não serve mais como login (o web orienta a entrar normalmente).
        if (usuario.EmailConfirmed || !(await usuarios.ConfirmEmailAsync(usuario, token)).Succeeded)
        {
            return ResultadoAutenticacao.Falhou(FalhaAutenticacao.LinkInvalido);
        }

        // Uso único: invalida o link (e outros tokens pendentes) depois de abrir a sessão.
        await usuarios.UpdateSecurityStampAsync(usuario);

        return ResultadoAutenticacao.Ok(await tokens.EmitirAsync(usuario, userAgent, ct));
    }

    public async Task<ResultadoAutenticacao> EntrarAsync(string emailInformado, string senha, string? userAgent, CancellationToken ct)
    {
        var usuario = await usuarios.FindByEmailAsync((emailInformado ?? "").Trim());
        if (usuario is null)
        {
            return ResultadoAutenticacao.Falhou(FalhaAutenticacao.CredenciaisInvalidas);
        }

        if (await usuarios.IsLockedOutAsync(usuario))
        {
            return ResultadoAutenticacao.Falhou(FalhaAutenticacao.ContaBloqueada);
        }

        if (!await usuarios.CheckPasswordAsync(usuario, senha ?? ""))
        {
            await usuarios.AccessFailedAsync(usuario);
            return ResultadoAutenticacao.Falhou(
                await usuarios.IsLockedOutAsync(usuario) ? FalhaAutenticacao.ContaBloqueada : FalhaAutenticacao.CredenciaisInvalidas);
        }

        await usuarios.ResetAccessFailedCountAsync(usuario);

        if (!usuario.EmailConfirmed)
        {
            await EnviarConfirmacaoAsync(usuario, ct);
            return ResultadoAutenticacao.Falhou(FalhaAutenticacao.EmailNaoConfirmado);
        }

        return ResultadoAutenticacao.Ok(await tokens.EmitirAsync(usuario, userAgent, ct));
    }

    public async Task SolicitarLinkAsync(string emailInformado, CancellationToken ct)
    {
        var usuario = await usuarios.FindByEmailAsync((emailInformado ?? "").Trim());
        if (usuario is null || await usuarios.IsLockedOutAsync(usuario))
        {
            return;
        }

        var token = await usuarios.GenerateUserTokenAsync(usuario, LinkMagicoTokenProvider.Nome, LinkMagicoTokenProvider.Proposito);
        var link = Link("/entrar/link", usuario.Id, token);
        await EnviarAsync(ModelosEmail.LinkDeAcesso(usuario.Email!, await NomeAsync(usuario, ct), link, _opcoes.MinutosLinkMagico), ct);
    }

    public async Task<ResultadoAutenticacao> EntrarComLinkAsync(Guid usuarioId, string tokenCodificado, string? userAgent, CancellationToken ct)
    {
        var usuario = await usuarios.FindByIdAsync(usuarioId.ToString());
        var token = CodificacaoToken.Decodificar(tokenCodificado);
        if (usuario is null || token is null
            || await usuarios.IsLockedOutAsync(usuario)
            || !await usuarios.VerifyUserTokenAsync(usuario, LinkMagicoTokenProvider.Nome, LinkMagicoTokenProvider.Proposito, token))
        {
            return ResultadoAutenticacao.Falhou(FalhaAutenticacao.LinkInvalido);
        }

        // Uso único: trocar o security stamp invalida este e os demais tokens pendentes.
        await usuarios.UpdateSecurityStampAsync(usuario);
        if (!usuario.EmailConfirmed)
        {
            usuario.EmailConfirmed = true;
            await usuarios.UpdateAsync(usuario);
        }

        return ResultadoAutenticacao.Ok(await tokens.EmitirAsync(usuario, userAgent, ct));
    }

    public async Task SolicitarRedefinicaoSenhaAsync(string emailInformado, CancellationToken ct)
    {
        var usuario = await usuarios.FindByEmailAsync((emailInformado ?? "").Trim());
        if (usuario is null)
        {
            return;
        }

        var token = await usuarios.GeneratePasswordResetTokenAsync(usuario);
        await EnviarAsync(ModelosEmail.RedefinirSenha(usuario.Email!, await NomeAsync(usuario, ct), Link("/redefinir-senha", usuario.Id, token)), ct);
    }

    public async Task<ResultadoAutenticacao> RedefinirSenhaAsync(Guid usuarioId, string tokenCodificado, string novaSenha, CancellationToken ct)
    {
        var usuario = await usuarios.FindByIdAsync(usuarioId.ToString());
        var token = CodificacaoToken.Decodificar(tokenCodificado);
        if (usuario is null || token is null)
        {
            return ResultadoAutenticacao.Falhou(FalhaAutenticacao.LinkInvalido);
        }

        var errosSenha = await ValidarSenhaAsync(novaSenha);
        if (errosSenha.Length > 0)
        {
            return ResultadoAutenticacao.Invalido(new Dictionary<string, string[]> { ["novaSenha"] = errosSenha });
        }

        var resultado = await usuarios.ResetPasswordAsync(usuario, token, novaSenha);
        if (!resultado.Succeeded)
        {
            return ResultadoAutenticacao.Falhou(FalhaAutenticacao.LinkInvalido);
        }

        // Quem redefiniu a senha provou ser dono do e-mail.
        if (!usuario.EmailConfirmed)
        {
            usuario.EmailConfirmed = true;
            await usuarios.UpdateAsync(usuario);
        }

        await usuarios.ResetAccessFailedCountAsync(usuario);
        if (!Contas.ServicoExclusao.EmExclusao(usuario))
        {
            // Desfaz o bloqueio por tentativas, nunca o de uma conta que pediu exclusão.
            await usuarios.SetLockoutEndDateAsync(usuario, null);
        }

        await tokens.RevogarTodasAsync(usuario.Id, ct);
        return ResultadoAutenticacao.Ok();
    }

    public async Task<ResultadoAutenticacao> EntrarComGoogleAsync(DadosLoginGoogle dados, string? userAgent, CancellationToken ct)
    {
        if (!google.Habilitado)
        {
            return ResultadoAutenticacao.Falhou(FalhaAutenticacao.LoginExternoIndisponivel);
        }

        var identidade = await google.ValidarAsync(dados.IdToken, ct);
        if (identidade is null || !identidade.EmailVerificado || !EmailValido(identidade.Email))
        {
            return ResultadoAutenticacao.Falhou(FalhaAutenticacao.CredenciaisInvalidas);
        }

        var usuario = await usuarios.FindByLoginAsync(identidade.Provedor, identidade.IdExterno);
        if (usuario is null)
        {
            usuario = await usuarios.FindByEmailAsync(identidade.Email);
            if (usuario is not null)
            {
                // E-mail verificado pelo Google: vincula a conta existente.
                await usuarios.AddLoginAsync(usuario, new UserLoginInfo(identidade.Provedor, identidade.IdExterno, identidade.Provedor));
                if (!usuario.EmailConfirmed)
                {
                    usuario.EmailConfirmed = true;
                    await usuarios.UpdateAsync(usuario);
                }
            }
            else
            {
                if (!dados.DeclaraMaiorDe16 || !dados.AceitaTermos)
                {
                    return ResultadoAutenticacao.Falhou(FalhaAutenticacao.TermosNecessarios);
                }

                usuario = await CriarContaExternaAsync(identidade, ct);
            }
        }

        if (await usuarios.IsLockedOutAsync(usuario))
        {
            return ResultadoAutenticacao.Falhou(FalhaAutenticacao.ContaBloqueada);
        }

        return ResultadoAutenticacao.Ok(await tokens.EmitirAsync(usuario, userAgent, ct));
    }

    private async Task<Usuario> CriarContaExternaAsync(IdentidadeExterna identidade, CancellationToken ct)
    {
        await using var transacao = await db.Database.BeginTransactionAsync(ct);
        var usuario = new Usuario
        {
            Id = Guid.CreateVersion7(),
            UserName = identidade.Email,
            Email = identidade.Email,
            EmailConfirmed = true,
            CriadoEm = relogio.GetUtcNow(),
        };
        Garantir(await usuarios.CreateAsync(usuario));
        Garantir(await usuarios.AddLoginAsync(usuario, new UserLoginInfo(identidade.Provedor, identidade.IdExterno, identidade.Provedor)));

        var nome = Perfil.NormalizarNome(identidade.Nome);
        db.Perfis.Add(Perfil.Criar(usuario.Id, nome.Length > 0 ? nome : identidade.Email.Split('@')[0], relogio.GetUtcNow()));
        await db.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        return usuario;
    }

    private async Task EnviarConfirmacaoAsync(Usuario usuario, CancellationToken ct)
    {
        var token = await usuarios.GenerateEmailConfirmationTokenAsync(usuario);
        await EnviarAsync(ModelosEmail.ConfirmarEmail(usuario.Email!, await NomeAsync(usuario, ct), Link("/confirmar-email", usuario.Id, token)), ct);
    }

    /// <summary>Falha no envio não derruba o fluxo: o usuário pode pedir reenvio.</summary>
    private async Task EnviarAsync(EmailMensagem mensagem, CancellationToken ct)
    {
        try
        {
            await email.EnviarAsync(mensagem, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogFalhaEnvio(logger, ex, mensagem.Assunto);
        }
    }

    private async Task<string[]> ValidarSenhaAsync(string? senha)
    {
        var erros = new List<string>();
        foreach (var validador in usuarios.PasswordValidators)
        {
            var resultado = await validador.ValidateAsync(usuarios, null!, senha ?? "");
            erros.AddRange(resultado.Errors.Select(e => e.Description));
        }

        return [.. erros];
    }

    private async Task<string> NomeAsync(Usuario usuario, CancellationToken ct) =>
        await db.Perfis.Where(p => p.UsuarioId == usuario.Id).Select(p => p.NomeExibicao).SingleOrDefaultAsync(ct)
        ?? usuario.Email!.Split('@')[0];

    private string Link(string caminho) => $"{_opcoes.UrlWeb.TrimEnd('/')}{caminho}";

    private string Link(string caminho, Guid usuarioId, string token) =>
        $"{Link(caminho)}?u={usuarioId}&t={CodificacaoToken.Codificar(token)}";

    private static bool EmailValido(string email) =>
        email.Length is > 3 and <= 254 && MailAddress.TryCreate(email, out var endereco) && endereco.Address == email;

    private static void Garantir(IdentityResult resultado)
    {
        if (!resultado.Succeeded)
        {
            throw new InvalidOperationException(string.Join("; ", resultado.Errors.Select(e => e.Description)));
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Falha ao enviar e-mail \"{Assunto}\".")]
    private static partial void LogFalhaEnvio(ILogger logger, Exception ex, string assunto);
}
