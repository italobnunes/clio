using System.Net.Mail;
using Clio.Infrastructure.Autenticacao;
using Clio.Infrastructure.Email;
using Clio.Infrastructure.Identity;
using Clio.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Clio.Infrastructure.Contas;

public sealed record LoginVinculado(string Provedor);

public sealed record DadosConta(string Email, bool TemSenha, IReadOnlyList<LoginVinculado> Logins, string NomeExibicao, string FusoHorario);

/// <summary>Resultado de uma operação de conta: erros por campo, ou nada (deu certo).</summary>
public sealed record ResultadoConta(IReadOnlyDictionary<string, string[]>? Erros = null, ParDeTokens? Tokens = null)
{
    public bool Sucesso => Erros is null;

    public static ResultadoConta Ok(ParDeTokens? tokens = null) => new(Tokens: tokens);

    public static ResultadoConta Erro(string campo, params string[] mensagens) =>
        new(new Dictionary<string, string[]> { [campo] = mensagens });
}

/// <summary>
/// A conta de quem está conectado (docs/03 §2.9): perfil básico, senha, e-mail e logins vinculados.
/// Trocar o e-mail exige confirmar o novo endereço; o antigo recebe um aviso.
/// </summary>
public sealed partial class ServicoConta(
    UserManager<Usuario> usuarios,
    ClioDbContext db,
    ServicoTokens tokens,
    IEnviadorEmail email,
    IValidadorTokenGoogle google,
    IOptions<OpcoesAutenticacao> opcoes,
    ILogger<ServicoConta> logger)
{
    public async Task<DadosConta?> ObterAsync(Guid usuarioId, CancellationToken ct)
    {
        var usuario = await usuarios.FindByIdAsync(usuarioId.ToString());
        var perfil = await db.Perfis.AsNoTracking().SingleOrDefaultAsync(p => p.UsuarioId == usuarioId, ct);
        if (usuario is null || perfil is null)
        {
            return null;
        }

        var logins = await usuarios.GetLoginsAsync(usuario);
        return new DadosConta(
            usuario.Email!, await usuarios.HasPasswordAsync(usuario),
            [.. logins.Select(l => new LoginVinculado(l.LoginProvider.ToLowerInvariant()))],
            perfil.NomeExibicao, perfil.FusoHorario);
    }

    public async Task<ResultadoConta> AtualizarPerfilAsync(Guid usuarioId, string? nome, string? fuso, CancellationToken ct)
    {
        var erros = new Dictionary<string, string[]>();
        var nomeNormalizado = Clio.Domain.Contas.Perfil.NormalizarNome(nome);
        if (nome is not null && nomeNormalizado.Length == 0)
        {
            erros["nomeExibicao"] = ["Informe como quer ser chamado."];
        }

        if (fuso is not null && !Fusos.Valido(fuso))
        {
            erros["fusoHorario"] = ["Fuso horário desconhecido."];
        }

        if (erros.Count > 0)
        {
            return new ResultadoConta(erros);
        }

        var perfil = await db.Perfis.SingleAsync(p => p.UsuarioId == usuarioId, ct);
        if (nome is not null)
        {
            perfil.DefinirNome(nomeNormalizado);
        }

        if (fuso is not null)
        {
            perfil.DefinirFuso(fuso);
        }

        await db.SaveChangesAsync(ct);
        return ResultadoConta.Ok();
    }

    /// <summary>
    /// Troca a senha (ou cria uma, para quem entrou só por link ou Google). Encerra as outras
    /// sessões e devolve tokens novos para esta.
    /// </summary>
    public async Task<ResultadoConta> DefinirSenhaAsync(Guid usuarioId, string? senhaAtual, string? novaSenha, string? userAgent, CancellationToken ct)
    {
        var usuario = await usuarios.FindByIdAsync(usuarioId.ToString());
        if (usuario is null)
        {
            return ResultadoConta.Erro("usuario", "Conta não encontrada.");
        }

        var errosSenha = await ValidarSenhaAsync(novaSenha);
        if (errosSenha.Length > 0)
        {
            return ResultadoConta.Erro("novaSenha", errosSenha);
        }

        IdentityResult resultado;
        if (await usuarios.HasPasswordAsync(usuario))
        {
            if (!await usuarios.CheckPasswordAsync(usuario, senhaAtual ?? ""))
            {
                return ResultadoConta.Erro("senhaAtual", "Senha atual incorreta.");
            }

            resultado = await usuarios.ChangePasswordAsync(usuario, senhaAtual!, novaSenha!);
        }
        else
        {
            resultado = await usuarios.AddPasswordAsync(usuario, novaSenha!);
        }

        if (!resultado.Succeeded)
        {
            return ResultadoConta.Erro("novaSenha", [.. resultado.Errors.Select(e => e.Description)]);
        }

        await tokens.RevogarTodasAsync(usuario.Id, ct);
        return ResultadoConta.Ok(await tokens.EmitirAsync(usuario, userAgent, ct));
    }

    /// <summary>
    /// Pede a troca do e-mail: o link vai para o novo endereço e o antigo recebe um aviso. Se o
    /// novo já tem conta, quem chama não fica sabendo (o dono daquele endereço é avisado).
    /// </summary>
    public async Task<ResultadoConta> SolicitarTrocaEmailAsync(Guid usuarioId, string? novoEmail, string? senha, CancellationToken ct)
    {
        var usuario = await usuarios.FindByIdAsync(usuarioId.ToString());
        if (usuario is null)
        {
            return ResultadoConta.Erro("usuario", "Conta não encontrada.");
        }

        var novo = (novoEmail ?? "").Trim();
        if (!EmailValido(novo))
        {
            return ResultadoConta.Erro("novoEmail", "Informe um e-mail válido.");
        }

        if (string.Equals(novo, usuario.Email, StringComparison.OrdinalIgnoreCase))
        {
            return ResultadoConta.Erro("novoEmail", "Este já é o e-mail da conta.");
        }

        if (await usuarios.HasPasswordAsync(usuario) && !await usuarios.CheckPasswordAsync(usuario, senha ?? ""))
        {
            return ResultadoConta.Erro("senha", "Senha incorreta.");
        }

        var nome = await NomeAsync(usuario.Id, ct);
        if (await usuarios.FindByEmailAsync(novo) is not null)
        {
            await EnviarAsync(ModelosEmail.EmailJaEmUso(novo, Link("/entrar")), ct);
            return ResultadoConta.Ok();
        }

        var token = await usuarios.GenerateChangeEmailTokenAsync(usuario, novo);
        var link = $"{Link("/confirmar-novo-email")}?u={usuario.Id}&e={Uri.EscapeDataString(novo)}&t={CodificacaoToken.Codificar(token)}";
        await EnviarAsync(ModelosEmail.ConfirmarNovoEmail(novo, nome, link), ct);
        await EnviarAsync(ModelosEmail.AvisoTrocaEmail(usuario.Email!, nome, novo, Link("/recuperar-senha")), ct);
        return ResultadoConta.Ok();
    }

    /// <summary>Conclui a troca pelo link do e-mail novo. O nome de usuário acompanha o e-mail.</summary>
    public async Task<bool> ConfirmarTrocaEmailAsync(Guid usuarioId, string? novoEmail, string? tokenCodificado, CancellationToken ct)
    {
        var usuario = await usuarios.FindByIdAsync(usuarioId.ToString());
        var token = CodificacaoToken.Decodificar(tokenCodificado);
        var novo = (novoEmail ?? "").Trim();
        if (usuario is null || token is null || !EmailValido(novo))
        {
            return false;
        }

        await using var transacao = await db.Database.BeginTransactionAsync(ct);
        if (!(await usuarios.ChangeEmailAsync(usuario, novo, token)).Succeeded
            || !(await usuarios.SetUserNameAsync(usuario, novo)).Succeeded)
        {
            return false;
        }

        await transacao.CommitAsync(ct);
        return true;
    }

    /// <summary>Vincula uma conta Google à conta conectada (o e-mail do Google pode ser outro).</summary>
    public async Task<ResultadoConta> VincularGoogleAsync(Guid usuarioId, string? idToken, CancellationToken ct)
    {
        if (!google.Habilitado)
        {
            return ResultadoConta.Erro("provedor", "O login com Google não está disponível.");
        }

        var usuario = await usuarios.FindByIdAsync(usuarioId.ToString());
        var identidade = await google.ValidarAsync(idToken ?? "", ct);
        if (usuario is null || identidade is null)
        {
            return ResultadoConta.Erro("idToken", "Não foi possível confirmar a conta Google.");
        }

        var dono = await usuarios.FindByLoginAsync(identidade.Provedor, identidade.IdExterno);
        if (dono is not null)
        {
            return dono.Id == usuario.Id
                ? ResultadoConta.Ok()
                : ResultadoConta.Erro("idToken", "Esta conta Google já está vinculada a outro usuário do Clio.");
        }

        var resultado = await usuarios.AddLoginAsync(usuario, new UserLoginInfo(identidade.Provedor, identidade.IdExterno, identidade.Provedor));
        return resultado.Succeeded
            ? ResultadoConta.Ok()
            : ResultadoConta.Erro("idToken", [.. resultado.Errors.Select(e => e.Description)]);
    }

    /// <summary>
    /// Desvincula um login externo. Sempre seguro: o link de acesso por e-mail continua
    /// funcionando, então ninguém fica trancado para fora.
    /// </summary>
    public async Task<bool> DesvincularAsync(Guid usuarioId, string provedor, CancellationToken ct)
    {
        var usuario = await usuarios.FindByIdAsync(usuarioId.ToString());
        if (usuario is null)
        {
            return false;
        }

        var login = (await usuarios.GetLoginsAsync(usuario))
            .FirstOrDefault(l => string.Equals(l.LoginProvider, provedor, StringComparison.OrdinalIgnoreCase));
        return login is not null && (await usuarios.RemoveLoginAsync(usuario, login.LoginProvider, login.ProviderKey)).Succeeded;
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

    private async Task<string> NomeAsync(Guid usuarioId, CancellationToken ct) =>
        await db.Perfis.Where(p => p.UsuarioId == usuarioId).Select(p => p.NomeExibicao).SingleOrDefaultAsync(ct) ?? "";

    /// <summary>Falha no envio não derruba o fluxo: a pessoa pode pedir de novo.</summary>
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

    private string Link(string caminho) => $"{opcoes.Value.UrlWeb.TrimEnd('/')}{caminho}";

    private static bool EmailValido(string email) =>
        email.Length is > 3 and <= 254 && MailAddress.TryCreate(email, out var endereco) && endereco.Address == email;

    [LoggerMessage(Level = LogLevel.Error, Message = "Falha ao enviar e-mail \"{Assunto}\".")]
    private static partial void LogFalhaEnvio(ILogger logger, Exception ex, string assunto);
}
