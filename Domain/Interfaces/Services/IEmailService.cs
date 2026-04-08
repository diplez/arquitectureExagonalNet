namespace ArquicExagonal.Domain.Interfaces.Services;

/// <summary>
/// Puerto de salida para el servicio de email.
/// El Domain define QUÉ necesita; Infrastructure decide CÓMO enviarlo (SMTP, SendGrid, etc.).
/// </summary>
public interface IEmailService
{
    Task SendAsync(EmailMessage message, CancellationToken ct = default);
}

public record EmailMessage(
    string To,
    string Subject,
    string Body,
    bool IsHtml = false,
    string? Cc = null
);
