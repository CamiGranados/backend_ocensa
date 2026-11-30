using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using DashboardApi.Config;

namespace DashboardApi.Services;

// Un correo ya armado: versión HTML + versión de texto plano (multipart/alternative).
public record EmailMessage(string To, string ToName, string Subject, string HtmlBody, string TextBody);

// Interface
// La lógica (invitaciones, etc.) solo conoce esta interfaz. Para pasar a SendGrid o Amazon SES
// basta otra implementación registrada en Program.cs en lugar de SmtpEmailSender.
public interface IEmailSender
{
    // Lanza excepción si no se pudo entregar al servidor de correo.
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

// Implementation: SMTP con MailKit (System.Net.Mail.SmtpClient está obsoleto).
public class SmtpEmailSender : IEmailSender
{
    // Sin esto MailKit espera hasta 2 minutos si el servidor no responde, y el POST que crea el
    // usuario quedaría colgado todo ese tiempo.
    private const int TimeoutMs = 30_000;

    private readonly EmailOptions _options;

    public SmtpEmailSender(IOptions<EmailOptions> options)
    {
        _options = options.Value;
    }

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.Host) || string.IsNullOrWhiteSpace(_options.From))
            throw new InvalidOperationException("Falta configurar Email:Host y Email:From.");

        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(_options.FromName, _options.From));
        mime.To.Add(new MailboxAddress(message.ToName, message.To));
        mime.Subject = message.Subject;
        mime.Body = new BodyBuilder
        {
            HtmlBody = message.HtmlBody,
            TextBody = message.TextBody
        }.ToMessageBody();

        var security = !_options.UseSsl
            ? SecureSocketOptions.None
            : _options.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;

        using var client = new SmtpClient { Timeout = TimeoutMs };
        await client.ConnectAsync(_options.Host, _options.Port, security, cancellationToken);

        if (!string.IsNullOrEmpty(_options.Username))
            await client.AuthenticateAsync(_options.Username, _options.Password ?? string.Empty, cancellationToken);

        // MailKit 5: el envío recibe un SendRequest (remitente y destinatarios salen de los encabezados).
        await client.SendAsync(new SendRequest(mime), cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }
}
