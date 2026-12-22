using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using DashboardApi.Config;
using DashboardApi.Data;
using DashboardApi.DTOs;
using DashboardApi.Models;

namespace DashboardApi.Services;

// Interface
public interface IPasswordResetService
{
    // Lo usa POST api/auth/forgot-password para decidir la respuesta antes de encolar el envío.
    Task<PasswordResetEligibility> CheckAsync(string email, CancellationToken cancellationToken);

    // Lo llama PasswordResetWorker, en segundo plano. Si el correo es de un usuario activo que ya
    // tiene contraseña, vence sus enlaces anteriores, crea uno nuevo y se lo envía. Si no (el
    // estado cambió desde CheckAsync, o pidió otro hace menos de CooldownSeconds), no hace nada.
    Task RequestAsync(string email, string? requestedFromIp, CancellationToken cancellationToken);

    // null si el token no es válido (no existe, ya se usó, venció o el usuario está inactivo).
    Task<PasswordResetResponseDto?> GetAsync(string token, CancellationToken cancellationToken);

    // false si el token no es válido. Cambia la contraseña, marca el enlace como usado y vence
    // los demás del usuario, en una sola transacción.
    Task<bool> ResetPasswordAsync(string token, string password, CancellationToken cancellationToken);
}

// Qué pasa con una solicitud de "¿Olvidó su contraseña?". NotFound y Eligible se responden igual
// (no se revela si un correo activo está registrado); Blocked y PasswordNotSet tienen su propio
// mensaje, decisión de producto: a esas cuentas no les llegaría nada y el usuario no sabría por qué.
public enum PasswordResetEligibility
{
    Eligible,
    NotFound,
    Blocked,
    PasswordNotSet
}

// Implementation
public class PasswordResetService : IPasswordResetService
{
    public const string ResetPasswordPath = "/restablecer-contrasena";

    private readonly AppDbContext _context;
    private readonly IEmailTemplateRenderer _renderer;
    private readonly IEmailSender _emailSender;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly PasswordResetOptions _options;
    private readonly InvitationOptions _appOptions;
    private readonly ILogger<PasswordResetService> _logger;

    public PasswordResetService(
        AppDbContext context,
        IEmailTemplateRenderer renderer,
        IEmailSender emailSender,
        IPasswordHasher<User> passwordHasher,
        IOptions<PasswordResetOptions> options,
        IOptions<InvitationOptions> appOptions,
        ILogger<PasswordResetService> logger)
    {
        _context = context;
        _renderer = renderer;
        _emailSender = emailSender;
        _passwordHasher = passwordHasher;
        _options = options.Value;
        _appOptions = appOptions.Value;
        _logger = logger;
    }

    public async Task<PasswordResetEligibility> CheckAsync(string email, CancellationToken cancellationToken)
    {
        var user = await FindUserAsync(email, cancellationToken);
        return EligibilityOf(user);
    }

    public async Task RequestAsync(string email, string? requestedFromIp, CancellationToken cancellationToken)
    {
        var user = await FindUserAsync(email, cancellationToken);

        // Sin el correo en el log: el log no debe servir para saber qué correos están registrados.
        if (user is null || EligibilityOf(user) != PasswordResetEligibility.Eligible)
        {
            _logger.LogInformation(
                "Recuperación de contraseña sin envío: el correo no es de un usuario activo con contraseña.");
            return;
        }

        var now = DateTime.UtcNow;
        var cooldownStart = now.AddSeconds(-_options.CooldownSeconds);

        var recent = await _context.PasswordResetTokens
            .AnyAsync(t => t.UserId == user.Id && t.CreatedAt > cooldownStart, cancellationToken);
        if (recent)
        {
            _logger.LogInformation(
                "Recuperación de contraseña sin envío: el usuario {UserId} pidió otro enlace hace menos de {Seconds} s.",
                user.Id, _options.CooldownSeconds);
            return;
        }

        // Solo funciona el último enlace enviado.
        await ExpireOpenTokensAsync(user.Id, now, cancellationToken);

        var token = SecureToken.Generate();
        _context.PasswordResetTokens.Add(new PasswordResetToken
        {
            UserId = user.Id,
            TokenHash = SecureToken.HashHex(token),
            ExpiresAt = now.AddMinutes(_options.ExpirationMinutes),
            CreatedAt = now,
            RequestedFromIp = requestedFromIp
        });
        await _context.SaveChangesAsync(cancellationToken);

        try
        {
            var values = new Dictionary<string, string>
            {
                ["AppName"] = _appOptions.AppName,
                ["FirstName"] = user.FirstName,
                ["Email"] = user.Email,
                ["ResetUrl"] = $"{_appOptions.FrontendBaseUrl.TrimEnd('/')}{ResetPasswordPath}?token={token}",
                ["Expiration"] = FormatDuration(_options.ExpirationMinutes),
                ["Year"] = now.Year.ToString(CultureInfo.InvariantCulture)
            };

            var html = await _renderer.RenderAsync("PasswordResetEmail.html", values, cancellationToken);
            var text = await _renderer.RenderAsync("PasswordResetEmail.txt", values, cancellationToken);
            // Las mismas imágenes incrustadas que el correo de invitación (<img src="cid:...">).
            EmailInlineImage[] images =
            [
                new("app-logo", "logo.png", _renderer.GetAsset("logo.png")),
                new("icon-mail", "email.png", _renderer.GetAsset("email.png"))
            ];

            await _emailSender.SendAsync(
                new EmailMessage(
                    user.Email, user.FirstName, $"Restablece tu contraseña de {_appOptions.AppName}", html, text, images),
                cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Sin el token ni la URL en el log: con ellos cualquiera con acceso al log podría usarlo.
            // El enlace queda creado pero nadie lo recibió; el usuario puede volver a pedirlo.
            _logger.LogError(ex, "No se pudo enviar el correo de recuperación al usuario {UserId}.", user.Id);
        }
    }

    public async Task<PasswordResetResponseDto?> GetAsync(string token, CancellationToken cancellationToken)
    {
        var reset = await FindValidAsync(token, cancellationToken);
        return reset is null
            ? null
            : new PasswordResetResponseDto { FirstName = reset.User.FirstName, Email = reset.User.Email };
    }

    public async Task<bool> ResetPasswordAsync(string token, string password, CancellationToken cancellationToken)
    {
        var reset = await FindValidAsync(token, cancellationToken);
        if (reset is null)
            return false;

        var now = DateTime.UtcNow;
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        // Se "reclama" el enlace con un UPDATE condicional: si llegan dos peticiones a la vez con
        // el mismo token, solo una encuentra UsedAt en null y la otra recibe 0 filas.
        var claimed = await _context.PasswordResetTokens
            .Where(t => t.Id == reset.Id && t.UsedAt == null && t.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, now), cancellationToken);

        if (claimed == 0)
            return false; // el using hace rollback

        // Si había pedido más de uno, ninguno de los otros sirve ya.
        await ExpireOpenTokensAsync(reset.UserId, now, cancellationToken);

        reset.User.PasswordHash = _passwordHasher.HashPassword(reset.User, password);
        reset.User.UpdatedAt = now;
        await _context.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private record UserForReset(long Id, string FirstName, string Email, bool IsActive, bool HasPassword);

    private Task<UserForReset?> FindUserAsync(string email, CancellationToken cancellationToken)
    {
        // Mismo criterio que UserService y LoginService: los correos se guardan en minúsculas.
        var normalizedEmail = email.Trim().ToLowerInvariant();

        return _context.Users
            .AsNoTracking()
            .Where(u => u.Email == normalizedEmail)
            .Select(u => new UserForReset(u.Id, u.FirstName, u.Email, u.IsActive, u.PasswordHash != null))
            .FirstOrDefaultAsync(cancellationToken);
    }

    // Bloqueado pesa más que "sin contraseña": aunque termine el registro, no podría entrar.
    private static PasswordResetEligibility EligibilityOf(UserForReset? user) => user switch
    {
        null => PasswordResetEligibility.NotFound,
        { IsActive: false } => PasswordResetEligibility.Blocked,
        { HasPassword: false } => PasswordResetEligibility.PasswordNotSet,
        _ => PasswordResetEligibility.Eligible
    };

    private Task<int> ExpireOpenTokensAsync(long userId, DateTime now, CancellationToken cancellationToken) =>
        _context.PasswordResetTokens
            .Where(t => t.UserId == userId && t.UsedAt == null && t.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ExpiresAt, now), cancellationToken);

    // Enlace vigente (con su usuario, rastreado por EF) o null. No distingue el motivo a
    // propósito: el endpoint responde lo mismo en todos los casos.
    private async Task<PasswordResetToken?> FindValidAsync(string token, CancellationToken cancellationToken)
    {
        if (!SecureToken.IsWellFormed(token))
            return null;

        var hashHex = SecureToken.HashHex(token);
        var reset = await _context.PasswordResetTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.TokenHash == hashHex, cancellationToken);

        if (reset is null || !SecureToken.Matches(reset.TokenHash, token))
            return null;

        var now = DateTime.UtcNow;
        if (reset.UsedAt != null || reset.ExpiresAt <= now || !reset.User.IsActive)
            return null;

        return reset;
    }

    // "1 hora", "2 horas", "30 minutos": para el texto "Este enlace vence en ..." del correo.
    private static string FormatDuration(int minutes)
    {
        if (minutes >= 60 && minutes % 60 == 0)
            return minutes == 60 ? "1 hora" : $"{minutes / 60} horas";
        return minutes == 1 ? "1 minuto" : $"{minutes} minutos";
    }
}
