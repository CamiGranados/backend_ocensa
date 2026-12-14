using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using DashboardApi.Config;
using DashboardApi.Data;
using DashboardApi.DTOs;
using DashboardApi.Models;

namespace DashboardApi.Services;

// Interface
public interface IInvitationService
{
    // Crea una invitación nueva (vence las anteriores sin usar del usuario) y envía el correo.
    // La invitación queda guardada aunque el envío falle: se puede reenviar después.
    Task<InvitationResult> CreateAndSendAsync(long userId, CancellationToken cancellationToken);

    // null si el token no es válido (no existe, ya se usó, venció o el usuario está inactivo).
    Task<InvitationResponseDto?> GetInvitationAsync(string token, CancellationToken cancellationToken);

    // false si el token no es válido. Guarda la contraseña y marca la invitación como usada en
    // una sola transacción.
    Task<bool> SetPasswordAsync(string token, string password, CancellationToken cancellationToken);
}

public enum InvitationResult
{
    Sent,
    EmailFailed,
    UserNotFound,
    UserInactive,
    PasswordAlreadySet
}

// Implementation
public class InvitationService : IInvitationService
{
    public const string SetPasswordPath = "/crear-contrasena";

    private readonly AppDbContext _context;
    private readonly IEmailTemplateRenderer _renderer;
    private readonly IEmailSender _emailSender;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly InvitationOptions _options;
    private readonly ILogger<InvitationService> _logger;

    public InvitationService(
        AppDbContext context,
        IEmailTemplateRenderer renderer,
        IEmailSender emailSender,
        IPasswordHasher<User> passwordHasher,
        IOptions<InvitationOptions> options,
        ILogger<InvitationService> logger)
    {
        _context = context;
        _renderer = renderer;
        _emailSender = emailSender;
        _passwordHasher = passwordHasher;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<InvitationResult> CreateAndSendAsync(long userId, CancellationToken cancellationToken)
    {
        var user = await _context.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new
            {
                u.FirstName,
                u.Email,
                u.IsActive,
                HasPassword = u.PasswordHash != null,
                CompanyName = u.Company.Name,
                RoleName = u.Role.Name
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (user is null)
            return InvitationResult.UserNotFound;
        if (user.HasPassword)
            return InvitationResult.PasswordAlreadySet;
        if (!user.IsActive)
            return InvitationResult.UserInactive;

        var now = DateTime.UtcNow;

        // Solo funciona el último enlace enviado: las invitaciones anteriores vigentes se vencen.
        await _context.UserInvitations
            .Where(i => i.UserId == userId && i.UsedAt == null && i.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.ExpiresAt, now), cancellationToken);

        // 32 bytes aleatorios → Base64Url (43 caracteres, seguros en una URL). En BD va solo el hash.
        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

        _context.UserInvitations.Add(new UserInvitation
        {
            UserId = userId,
            TokenHash = Convert.ToHexString(HashToken(token)),
            ExpiresAt = now.AddHours(_options.ExpirationHours),
            CreatedAt = now,
            // TODO(auth): guardar quién la envió (el correo del administrador autenticado).
            CreatedBy = null
        });
        await _context.SaveChangesAsync(cancellationToken);

        try
        {
            var values = new Dictionary<string, string>
            {
                ["AppName"] = _options.AppName,
                ["FirstName"] = user.FirstName,
                ["Email"] = user.Email,
                ["CompanyName"] = user.CompanyName,
                ["RoleName"] = user.RoleName,
                ["InvitationUrl"] = $"{_options.FrontendBaseUrl.TrimEnd('/')}{SetPasswordPath}?token={token}",
                ["ExpirationHours"] = _options.ExpirationHours.ToString(CultureInfo.InvariantCulture),
                ["Year"] = now.Year.ToString(CultureInfo.InvariantCulture)
            };

            var html = await _renderer.RenderAsync("InvitationEmail.html", values, cancellationToken);
            var text = await _renderer.RenderAsync("InvitationEmail.txt", values, cancellationToken);
            // Van dentro del correo; la plantilla las muestra con <img src="cid:...">.
            EmailInlineImage[] images =
            [
                new("app-logo", "logo.png", _renderer.GetAsset("logo.png")),
                new("icon-mail", "email.png", _renderer.GetAsset("email.png"))
            ];

            await _emailSender.SendAsync(
                new EmailMessage(user.Email, user.FirstName, $"Invitación a {_options.AppName}", html, text, images),
                cancellationToken);

            return InvitationResult.Sent;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Sin el token ni la URL en el log: con ellos cualquiera con acceso al log podría usarlo.
            _logger.LogError(ex, "No se pudo enviar el correo de invitación al usuario {UserId}.", userId);
            return InvitationResult.EmailFailed;
        }
    }

    public async Task<InvitationResponseDto?> GetInvitationAsync(string token, CancellationToken cancellationToken)
    {
        var invitation = await FindValidAsync(token, cancellationToken);
        return invitation is null
            ? null
            : new InvitationResponseDto { FirstName = invitation.User.FirstName, Email = invitation.User.Email };
    }

    public async Task<bool> SetPasswordAsync(string token, string password, CancellationToken cancellationToken)
    {
        var invitation = await FindValidAsync(token, cancellationToken);
        if (invitation is null)
            return false;

        var now = DateTime.UtcNow;
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        // Se "reclama" la invitación con un UPDATE condicional: si llegan dos peticiones a la vez
        // con el mismo token, solo una encuentra UsedAt en null y la otra recibe 0 filas.
        var claimed = await _context.UserInvitations
            .Where(i => i.Id == invitation.Id && i.UsedAt == null && i.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.UsedAt, now), cancellationToken);

        if (claimed == 0)
            return false; // el using hace rollback

        invitation.User.PasswordHash = _passwordHasher.HashPassword(invitation.User, password);
        invitation.User.UpdatedAt = now;
        await _context.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    // Invitación vigente (con su usuario, rastreado por EF) o null. No distingue el motivo a
    // propósito: el endpoint responde lo mismo en todos los casos.
    private async Task<UserInvitation?> FindValidAsync(string token, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 200)
            return null;

        var hash = HashToken(token);
        var hashHex = Convert.ToHexString(hash);

        var invitation = await _context.UserInvitations
            .Include(i => i.User)
            .FirstOrDefaultAsync(i => i.TokenHash == hashHex, cancellationToken);

        if (invitation is null)
            return null;

        // La búsqueda ya es por hash (no por el token en claro), lo que por sí solo impide medir
        // tiempos para adivinarlo; la comparación en tiempo constante es una segunda verificación.
        if (!CryptographicOperations.FixedTimeEquals(Convert.FromHexString(invitation.TokenHash), hash))
            return null;

        var now = DateTime.UtcNow;
        if (invitation.UsedAt != null || invitation.ExpiresAt <= now || !invitation.User.IsActive)
            return null;

        return invitation;
    }

    private static byte[] HashToken(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));
}
