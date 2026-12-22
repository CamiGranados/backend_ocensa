using System.Globalization;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using DashboardApi.Config;
using DashboardApi.Data;
using DashboardApi.DTOs;
using DashboardApi.Models;

namespace DashboardApi.Services;

// Interface
public interface ILoginService
{
    // ipAddress y userAgent van al historial de accesos (UserAccessLogs).
    Task<LoginResult> LoginAsync(
        string email, string password, string? ipAddress, string? userAgent, CancellationToken cancellationToken);

    // ¿El token sigue sirviendo? No, si el usuario ya no existe, fue bloqueado o le cambiaron el
    // rol después de iniciar sesión. Program.cs lo revisa en cada petición autenticada.
    Task<bool> IsSessionValidAsync(ClaimsPrincipal principal, CancellationToken cancellationToken);
}

// InvalidCredentials = correo o contraseña incorrectos, o el usuario aún no definió su contraseña
// (AuthController responde lo mismo para no revelar cuál fue). Blocked solo se informa cuando la
// contraseña es correcta: quien no la conoce no puede saber si la cuenta está bloqueada.
public enum LoginStatus
{
    Ok,
    InvalidCredentials,
    Blocked
}

// Response solo viene con Status = Ok.
public record LoginResult(LoginStatus Status, LoginResponseDto? Response = null);

// Implementation
public class LoginService : ILoginService
{
    // Claims del token. Program.cs los usa para leer el usuario (User.Identity.Name = correo) y
    // el rol que revisa [Authorize(Roles = ...)].
    public const string EmailClaim = JwtRegisteredClaimNames.Email;
    public const string RoleClaim = "role";

    private readonly AppDbContext _context;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly IUserService _userService;
    private readonly JwtOptions _options;

    public LoginService(
        AppDbContext context,
        IPasswordHasher<User> passwordHasher,
        IUserService userService,
        IOptions<JwtOptions> options)
    {
        _context = context;
        _passwordHasher = passwordHasher;
        _userService = userService;
        _options = options.Value;
    }

    public async Task<LoginResult> LoginAsync(
        string email, string password, string? ipAddress, string? userAgent, CancellationToken cancellationToken)
    {
        // Mismo criterio que UserService: el correo se guarda en minúsculas.
        var normalizedEmail = email.Trim().ToLowerInvariant();

        var user = await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail, cancellationToken);

        if (user is null || user.PasswordHash is null)
            return new LoginResult(LoginStatus.InvalidCredentials);

        var result = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (result == PasswordVerificationResult.Failed)
            return new LoginResult(LoginStatus.InvalidCredentials);

        // Bloqueado (IsActive = false): no entra aunque la contraseña sea correcta.
        if (!user.IsActive)
            return new LoginResult(LoginStatus.Blocked);

        // Hash con parámetros viejos de PasswordHasher: se rehace con los actuales.
        if (result == PasswordVerificationResult.SuccessRehashNeeded)
            user.PasswordHash = _passwordHasher.HashPassword(user, password);

        var now = DateTime.UtcNow;
        user.LastAccessAt = now;
        _context.UserAccessLogs.Add(new UserAccessLog
        {
            UserId = user.Id,
            AccessedAt = now,
            IpAddress = Truncate(ipAddress, 45),
            UserAgent = Truncate(userAgent, 512)
        });
        await _context.SaveChangesAsync(cancellationToken);

        var expiresAt = DateTime.UtcNow.AddHours(_options.ExpirationHours);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            Expires = expiresAt,
            SigningCredentials = new SigningCredentials(SigningKey(_options.Key), SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = user.Id.ToString(CultureInfo.InvariantCulture),
                [EmailClaim] = user.Email,
                [RoleClaim] = user.Role.Name
            }
        });

        return new LoginResult(LoginStatus.Ok, new LoginResponseDto
        {
            Token = token,
            ExpiresAt = expiresAt,
            User = (await _userService.GetUserAsync(user.Id, cancellationToken))!
        });
    }

    public async Task<bool> IsSessionValidAsync(ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        if (!long.TryParse(principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value,
                NumberStyles.None, CultureInfo.InvariantCulture, out var userId))
            return false;

        var role = principal.FindFirst(RoleClaim)?.Value;

        return await _context.Users.AnyAsync(
            u => u.Id == userId && u.IsActive && u.Role.Name == role,
            cancellationToken);
    }

    private static string? Truncate(string? value, int maxLength) =>
        string.IsNullOrWhiteSpace(value) ? null
        : value.Length <= maxLength ? value
        : value[..maxLength];

    // La misma llave firma el token aquí y lo valida en Program.cs.
    public static SymmetricSecurityKey SigningKey(string key) => new(Encoding.UTF8.GetBytes(key));
}
