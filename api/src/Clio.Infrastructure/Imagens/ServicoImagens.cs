using Clio.Domain.Imagens;
using Clio.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Clio.Infrastructure.Imagens;

/// <summary>Envio autorizado: o cliente faz PUT do arquivo na URL, com o Content-Type informado.</summary>
public sealed record EnvioImagem(Guid Id, Uri Url, string Tipo, DateTimeOffset ExpiraEm);

public abstract record ResultadoImagem
{
    /// <summary>Imagem trocada; nula quando foi removida.</summary>
    public sealed record Definida(ImagemPublica? Imagem) : ResultadoImagem;

    public sealed record Invalida(Dictionary<string, string[]> Erros) : ResultadoImagem;

    public sealed record NaoEncontrada : ResultadoImagem;

    /// <summary>A obra está validada ou é de outra pessoa: a troca de capa passa pela moderação.</summary>
    public sealed record Bloqueada : ResultadoImagem;
}

/// <summary>
/// Capas e avatares (docs/10 §3.6). O cliente pede um envio, manda o arquivo direto para o
/// armazenamento pela URL assinada e confirma com o ID do envio. A API então lê o arquivo,
/// confere o conteúdo, grava as variantes numa versão nova e apaga o envio e a versão anterior.
/// </summary>
public sealed class ServicoImagens(
    ClioDbContext db,
    IArmazenamento armazenamento,
    UrlsImagem urls,
    IOptions<OpcoesArmazenamento> opcoes,
    TimeProvider relogio)
{
    private const string CampoEnvio = "envioId";

    public async Task<(EnvioImagem? Envio, Dictionary<string, string[]>? Erros)> PedirEnvioAsync(
        Guid usuarioId, string? tipo, long tamanho, CancellationToken ct)
    {
        if (RegrasImagem.ValidarPedido(tipo, tamanho) is { } erro)
        {
            return (null, new() { [tipo is null || !RegrasImagem.TiposAceitos.Contains(tipo) ? "tipo" : "tamanho"] = [erro] });
        }

        var id = Guid.CreateVersion7();
        var expiraEm = relogio.GetUtcNow().AddMinutes(opcoes.Value.MinutosEnvio);
        var url = await armazenamento.GerarUrlEnvioAsync(UrlsImagem.ChaveEnvio(usuarioId, id), tipo!, expiraEm, ct);
        return (new EnvioImagem(id, url, tipo!, expiraEm), null);
    }

    public async Task<ResultadoImagem> DefinirCapaAsync(Guid obraId, Guid usuarioId, Guid? envioId, CancellationToken ct)
    {
        var obra = await db.Obras.SingleOrDefaultAsync(o => o.Id == obraId, ct);
        if (obra is null || !obra.VisivelPara(usuarioId))
        {
            return new ResultadoImagem.NaoEncontrada();
        }

        if (!obra.PodeEditarCapa(usuarioId))
        {
            return new ResultadoImagem.Bloqueada();
        }

        var prefixo = UrlsImagem.PrefixoCapa(obraId);
        var (versao, erros) = await NovaVersaoAsync(usuarioId, envioId, prefixo, FinalidadeImagem.Capa, ct);
        if (erros is not null)
        {
            return new ResultadoImagem.Invalida(erros);
        }

        var anterior = obra.DefinirCapa(versao);
        await db.SaveChangesAsync(ct);
        await ApagarVersaoAsync(prefixo, anterior, ct);
        return new ResultadoImagem.Definida(urls.Capa(obraId, versao));
    }

    public async Task<ResultadoImagem> DefinirAvatarAsync(Guid usuarioId, Guid? envioId, CancellationToken ct)
    {
        var perfil = await db.Perfis.SingleOrDefaultAsync(p => p.UsuarioId == usuarioId, ct);
        if (perfil is null)
        {
            return new ResultadoImagem.NaoEncontrada();
        }

        var prefixo = UrlsImagem.PrefixoAvatar(usuarioId);
        var (versao, erros) = await NovaVersaoAsync(usuarioId, envioId, prefixo, FinalidadeImagem.Avatar, ct);
        if (erros is not null)
        {
            return new ResultadoImagem.Invalida(erros);
        }

        var anterior = perfil.DefinirAvatar(versao);
        await db.SaveChangesAsync(ct);
        await ApagarVersaoAsync(prefixo, anterior, ct);
        return new ResultadoImagem.Definida(urls.Avatar(usuarioId, versao));
    }

    /// <summary>Sem envio, remove a imagem (versão nula). Com envio, processa e grava as variantes.</summary>
    private async Task<(Guid? Versao, Dictionary<string, string[]>? Erros)> NovaVersaoAsync(
        Guid usuarioId, Guid? envioId, string prefixo, FinalidadeImagem finalidade, CancellationToken ct)
    {
        if (envioId is not { } id)
        {
            return (null, null);
        }

        var chaveEnvio = UrlsImagem.ChaveEnvio(usuarioId, id);
        var objeto = await armazenamento.LerAsync(chaveEnvio, RegrasImagem.TamanhoMaximo, ct);
        if (objeto is null)
        {
            return (null, Erro("Não encontramos a imagem enviada. Envie de novo."));
        }

        var resultado = objeto.Dados is null
            ? new ResultadoProcessamento.Invalida(RegrasImagem.MensagemTamanho)
            : ProcessadorImagem.Processar(objeto.Dados, finalidade);

        if (resultado is ResultadoProcessamento.Invalida invalida)
        {
            await armazenamento.ApagarAsync(chaveEnvio, ct);
            return (null, Erro(invalida.Motivo));
        }

        var versao = Guid.CreateVersion7();
        foreach (var (largura, dados) in ((ResultadoProcessamento.Pronta)resultado).Variantes)
        {
            await armazenamento.GravarAsync(UrlsImagem.ChaveVariante(prefixo, versao, largura), dados, ProcessadorImagem.TipoVariante, ct);
        }

        await armazenamento.ApagarAsync(chaveEnvio, ct);
        return (versao, null);
    }

    private Task ApagarVersaoAsync(string prefixo, Guid? versao, CancellationToken ct) =>
        versao is { } v ? armazenamento.ApagarPrefixoAsync($"{prefixo}{v}/", ct) : Task.CompletedTask;

    private static Dictionary<string, string[]> Erro(string mensagem) => new() { [CampoEnvio] = [mensagem] };
}
