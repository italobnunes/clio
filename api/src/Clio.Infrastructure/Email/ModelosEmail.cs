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

    private static EmailMensagem Montar(
        string para, string assunto, string saudacao, string corpo, string textoBotao, string link, string rodape)
    {
        static string h(string? valor) => WebUtility.HtmlEncode(valor) ?? "";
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
                    <tr><td style="padding-top:24px">
                      <a href="{h(link)}" style="display:inline-block;background:#C9A227;color:#161D3C;text-decoration:none;padding:12px 20px;border-radius:6px;font-weight:bold">{h(textoBotao)}</a>
                    </td></tr>
                    <tr><td style="padding-top:24px;font-size:12px;color:#46507A;word-break:break-all">Ou copie este endereço: {h(link)}</td></tr>
                    <tr><td style="padding-top:16px;font-size:12px;color:#46507A">{h(rodape)}</td></tr>
                  </table>
                </td></tr>
              </table>
            </body>
            </html>
            """;

        var texto = $"{saudacao}\n\n{corpo}\n\n{textoBotao}: {link}\n\n{rodape}\n";
        return new EmailMensagem(para, assunto, html, texto);
    }
}
