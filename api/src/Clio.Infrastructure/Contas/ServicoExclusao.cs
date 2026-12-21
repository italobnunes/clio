using Clio.Domain.Biblioteca;
using Clio.Domain.Obras;
using Clio.Infrastructure.Autenticacao;
using Clio.Infrastructure.Email;
using Clio.Infrastructure.Identity;
using Clio.Infrastructure.Imagens;
using Clio.Infrastructure.Jobs;
using Clio.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Clio.Infrastructure.Contas;

/// <summary>
/// Excluir conta (docs/04 §8, LGPD). O pedido bloqueia a conta e encerra as sessões na hora; um
/// job apaga de fato os dados pessoais e avisa por e-mail. Obras que a pessoa cadastrou e que já
/// foram validadas ficam no catálogo, sem autoria; as pendentes (só ela via) são apagadas.
/// </summary>
public sealed partial class ServicoExclusao(
    ClioDbContext db,
    UserManager<Usuario> usuarios,
    ServicoTokens tokens,
    IArmazenamento armazenamento,
    IFilaJobs fila,
    IEnviadorEmail email,
    ILogger<ServicoExclusao> logger)
{
    /// <summary>Marca da conta que pediu exclusão: bloqueada até o fim dos tempos.</summary>
    private static readonly DateTimeOffset BloqueioExclusao = new(9999, 12, 31, 0, 0, 0, TimeSpan.Zero);

    public static bool EmExclusao(Usuario usuario) => usuario.LockoutEnd >= BloqueioExclusao;

    /// <summary>
    /// Confirma quem pede: a senha, ou, para quem não tem senha (link ou Google), o e-mail da conta
    /// digitado. Devolve o erro, ou nulo.
    /// </summary>
    public async Task<ResultadoConta> PedirAsync(Guid usuarioId, string? senha, string? emailConfirmacao, CancellationToken ct)
    {
        var usuario = await usuarios.FindByIdAsync(usuarioId.ToString());
        if (usuario is null)
        {
            return ResultadoConta.Erro("usuario", "Conta não encontrada.");
        }

        if (await usuarios.HasPasswordAsync(usuario))
        {
            if (!await usuarios.CheckPasswordAsync(usuario, senha ?? ""))
            {
                return ResultadoConta.Erro("senha", "Senha incorreta.");
            }
        }
        else if (!string.Equals((emailConfirmacao ?? "").Trim(), usuario.Email, StringComparison.OrdinalIgnoreCase))
        {
            return ResultadoConta.Erro("emailConfirmacao", "Digite o e-mail da conta para confirmar.");
        }

        // Bloqueio permanente até o job apagar a conta: nenhum login (senha, link ou Google) entra.
        await usuarios.SetLockoutEnabledAsync(usuario, true);
        await usuarios.SetLockoutEndDateAsync(usuario, BloqueioExclusao);
        await tokens.RevogarTodasAsync(usuario.Id, ct);
        fila.Enfileirar<ServicoExclusao>(s => s.ExcluirAsync(usuario.Id, CancellationToken.None));
        return ResultadoConta.Ok();
    }

    /// <summary>
    /// Job: apaga tudo. Pode rodar de novo depois de uma falha (cada passo tolera o anterior já
    /// feito). O e-mail de despedida sai por último, com o endereço lido antes de apagar.
    /// </summary>
    public async Task ExcluirAsync(Guid usuarioId, CancellationToken ct)
    {
        var usuario = await usuarios.FindByIdAsync(usuarioId.ToString());
        if (usuario is null)
        {
            return;
        }

        var endereco = usuario.Email!;
        var nome = await db.Perfis.Where(p => p.UsuarioId == usuarioId).Select(p => p.NomeExibicao).SingleOrDefaultAsync(ct) ?? "";

        // Biblioteca: ciclos, eventos, progresso e anotações vão junto (cascata no banco).
        await db.Set<Registro>().Where(r => r.UsuarioId == usuarioId).ExecuteDeleteAsync(ct);

        // Obras pendentes que só ela via (e que ninguém mais registrou), com as capas.
        var pendentes = await db.Obras
            .Where(o => o.CriadaPor == usuarioId && o.StatusValidacao == StatusValidacao.Pendente)
            .Where(o => !db.Set<Registro>().Any(r => r.ObraId == o.Id))
            .Select(o => o.Id)
            .ToListAsync(ct);
        foreach (var obraId in pendentes)
        {
            await armazenamento.ApagarPrefixoAsync(UrlsImagem.PrefixoCapa(obraId), ct);
        }

        await db.Obras.Where(o => pendentes.Contains(o.Id)).ExecuteDeleteAsync(ct);

        await armazenamento.ApagarPrefixoAsync(UrlsImagem.PrefixoAvatar(usuarioId), ct);
        await armazenamento.ApagarPrefixoAsync($"envios/{usuarioId}/", ct);

        // Perfil, preferências, metas, sessões, exportações e logins caem em cascata com o usuário.
        var resultado = await usuarios.DeleteAsync(usuario);
        if (!resultado.Succeeded)
        {
            throw new InvalidOperationException(string.Join("; ", resultado.Errors.Select(e => e.Description)));
        }

        LogContaExcluida(logger, usuarioId);
        try
        {
            await email.EnviarAsync(ModelosEmail.ContaExcluida(endereco, nome), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogFalhaAviso(logger, ex, usuarioId);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Conta {UsuarioId} excluída.")]
    private static partial void LogContaExcluida(ILogger logger, Guid usuarioId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Conta {UsuarioId} excluída, mas o e-mail de despedida falhou.")]
    private static partial void LogFalhaAviso(ILogger logger, Exception ex, Guid usuarioId);
}
