using System.Net;

namespace Clio.Infrastructure.Email;

/// <summary>Mensagens transacionais em pt-BR. Visual simples, com a paleta do Clio.</summary>
public static class ModelosEmail
{
    public static EmailMensagem ConfirmarEmail(string para, string nome, string link) => Montar(
        para,
        "Confirme seu e-mail no Clio",
        $"Olá, {nome}!",
        "Falta só confirmar seu e-mail para abrir sua Biblioteca de Alexandria.",
        "Confirmar e-mail",
        link,
        "Se você não criou uma conta no Clio, pode ignorar esta mensagem.");

    public static EmailMensagem ContaJaExiste(string para, string linkEntrar, string linkRecuperar) => Montar(
        para,
        "Você já tem uma conta no Clio",
        "Olá!",
        $"Alguém tentou criar uma conta com este e-mail, mas ela já existe. Se foi você, é só entrar. Esqueceu a senha? Use este link: {linkRecuperar}",
        "Entrar no Clio",
        linkEntrar,
        "Se não foi você, pode ignorar esta mensagem: nada foi alterado.");

    public static EmailMensagem LinkDeAcesso(string para, string nome, string link, int minutos) => Montar(
        para,
        "Seu link de acesso ao Clio",
        $"Olá, {nome}!",
        $"Use o botão abaixo para entrar. O link vale por {minutos} minutos e funciona uma única vez.",
        "Entrar no Clio",
        link,
        "Se você não pediu este link, pode ignorar esta mensagem.");

    public static EmailMensagem RedefinirSenha(string para, string nome, string link) => Montar(
        para,
        "Redefina sua senha do Clio",
        $"Olá, {nome}!",
        "Recebemos um pedido para redefinir sua senha. Ao trocá-la, todas as suas sessões abertas serão encerradas.",
        "Redefinir senha",
        link,
        "Se você não pediu isso, ignore esta mensagem: sua senha continua a mesma.");

    public static EmailMensagem ConfirmarNovoEmail(string para, string nome, string link) => Montar(
        para,
        "Confirme seu novo e-mail no Clio",
        $"Olá, {nome}!",
        "Você pediu para usar este endereço na sua conta do Clio. Confirme para concluir a troca. O link vale por 3 horas.",
        "Confirmar novo e-mail",
        link,
        "Se você não pediu isso, ignore esta mensagem: nada muda.");

    public static EmailMensagem AvisoTrocaEmail(string para, string nome, string novoEmail, string linkRecuperar) => Montar(
        para,
        "Pedido de troca de e-mail no Clio",
        $"Olá, {nome}!",
        $"Recebemos um pedido para trocar o e-mail da sua conta para {novoEmail}. A troca só acontece quando o novo endereço for confirmado. Se não foi você, troque sua senha agora.",
        "Trocar senha",
        linkRecuperar,
        "Este aviso é enviado sempre que alguém pede a troca do e-mail da conta.");

    public static EmailMensagem EmailJaEmUso(string para, string linkEntrar) => Montar(
        para,
        "Este e-mail já tem uma conta no Clio",
        "Olá!",
        "Alguém tentou usar este endereço numa outra conta do Clio, mas ele já pertence a uma conta. Nada foi alterado.",
        "Entrar no Clio",
        linkEntrar,
        "Se não foi você, pode ignorar esta mensagem.");

    public static EmailMensagem ExportacaoPronta(string para, string nome, string link, int dias) => Montar(
        para,
        "Seus dados do Clio estão prontos",
        $"Olá, {nome}!",
        $"O arquivo com todos os seus dados (JSON e planilhas CSV) está pronto. Ele fica disponível por {dias} dias e só abre com você conectado.",
        "Baixar meus dados",
        link,
        "Se você não pediu isso, troque sua senha: alguém pode ter acessado sua conta.");

    public static EmailMensagem ConfirmarExclusao(string para, string nome, string link) => Montar(
        para,
        "Confirme a exclusão da sua conta do Clio",
        $"Olá, {nome}.",
        "Você pediu para excluir sua conta do Clio. Ao confirmar, você sai de todos os aparelhos e seus dados pessoais são apagados: biblioteca, ciclos, anotações, metas, avatar e preferências. Não dá para desfazer. O link vale por 3 horas.",
        "Confirmar exclusão",
        link,
        "Se você não pediu isso, ignore esta mensagem: sua conta continua como está.");

    public static EmailMensagem ContaExcluida(string para, string nome) => Montar(
        para,
        "Sua conta do Clio foi excluída",
        $"Olá, {nome}.",
        "Sua conta e os seus dados pessoais foram apagados do Clio: biblioteca, ciclos, anotações, metas, avatar e preferências. Obrigado por ter passado por aqui.",
        null,
        null,
        "Esta é a última mensagem que você recebe do Clio.");

    private static EmailMensagem Montar(
        string para, string assunto, string saudacao, string corpo, string? textoBotao, string? link, string rodape)
    {
        static string h(string? valor) => WebUtility.HtmlEncode(valor) ?? "";
        var botao = link is null
            ? ""
            : $"""
              <tr><td style="padding-top:24px">
                <a href="{h(link)}" style="display:inline-block;background:#C9A227;color:#161D3C;text-decoration:none;padding:12px 20px;border-radius:6px;font-weight:bold">{h(textoBotao)}</a>
              </td></tr>
              <tr><td style="padding-top:24px;font-size:12px;color:#46507A;word-break:break-all">Ou copie este endereço: {h(link)}</td></tr>
              """;
        var html = $"""
            <!doctype html>
            <html lang="pt-BR">
            <body style="margin:0;background:#F2EBDA;font-family:Arial,Helvetica,sans-serif;color:#161D3C">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="padding:32px 16px">
                <tr><td align="center">
                  <table role="presentation" width="100%" style="max-width:520px;background:#FBF8F0;border:1px solid #E4D9C0;border-radius:8px;padding:32px">
                    <tr><td style="font-family:Georgia,serif;letter-spacing:0.12em;font-size:22px;color:#7A6010">CLIO</td></tr>
                    <tr><td style="padding-top:24px;font-size:18px">{h(saudacao)}</td></tr>
                    <tr><td style="padding-top:12px;font-size:15px;line-height:1.5;color:#46507A">{h(corpo)}</td></tr>
                    {botao}
                    <tr><td style="padding-top:16px;font-size:12px;color:#46507A">{h(rodape)}</td></tr>
                  </table>
                </td></tr>
              </table>
            </body>
            </html>
            """;

        var texto = link is null
            ? $"{saudacao}\n\n{corpo}\n\n{rodape}\n"
            : $"{saudacao}\n\n{corpo}\n\n{textoBotao}: {link}\n\n{rodape}\n";
        return new EmailMensagem(para, assunto, html, texto);
    }
}
