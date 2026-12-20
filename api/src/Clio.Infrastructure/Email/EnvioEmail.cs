using System.ComponentModel.DataAnnotations;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Clio.Infrastructure.Email;

public sealed record EmailMensagem(string Para, string Assunto, string Html, string Texto);

public interface IEnviadorEmail
{
    Task EnviarAsync(EmailMensagem mensagem, CancellationToken ct);
}

/// <summary>Seção "Email". Em dev aponta para o Mailpit (infra/docker-compose.yml).</summary>
public sealed class OpcoesEmail
{
    public const string Secao = "Email";

    [Required, EmailAddress] public string Remetente { get; set; } = "nao-responda@clio.local";
    [Required] public string NomeRemetente { get; set; } = "Clio";
    [Required] public string SmtpHost { get; set; } = "localhost";
    [Range(1, 65535)] public int SmtpPorta { get; set; } = 1025;
    public string? SmtpUsuario { get; set; }
    public string? SmtpSenha { get; set; }

    /// <summary>Usar STARTTLS/SSL. Desligado só para o Mailpit local.</summary>
    public bool SmtpTls { get; set; } = true;
}

/// <summary>Envio por SMTP. O provedor transacional de produção (T5) também expõe SMTP.</summary>
public sealed class SmtpEnviadorEmail(IOptions<OpcoesEmail> opcoes) : IEnviadorEmail
{
    public async Task EnviarAsync(EmailMensagem mensagem, CancellationToken ct)
    {
        var o = opcoes.Value;
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(o.NomeRemetente, o.Remetente));
        mime.To.Add(MailboxAddress.Parse(mensagem.Para));
        mime.Subject = mensagem.Assunto;
        mime.Body = new BodyBuilder { HtmlBody = mensagem.Html, TextBody = mensagem.Texto }.ToMessageBody();

        using var smtp = new SmtpClient();
        await smtp.ConnectAsync(o.SmtpHost, o.SmtpPorta, o.SmtpTls ? SecureSocketOptions.StartTls : SecureSocketOptions.None, ct);
        if (!string.IsNullOrEmpty(o.SmtpUsuario))
        {
            await smtp.AuthenticateAsync(o.SmtpUsuario, o.SmtpSenha ?? "", ct);
        }

        await smtp.SendAsync(mime, ct);
        await smtp.DisconnectAsync(quit: true, ct);
    }
}
