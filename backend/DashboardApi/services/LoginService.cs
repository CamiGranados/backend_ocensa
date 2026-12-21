using System.Globalization;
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
    // null = correo o contraseña incorrectos, usuario inactivo o que aún no definió su contraseña.
    // AuthController responde lo mismo en todos los casos para no revelar cuál fue.
    Task<LoginResponseDto?> LoginAsync(string email, string password, CancellationToken cancellationToken);
}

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

    public async Task<LoginResponseDto?> LoginAsync(string email, string password, CancellationToken cancellationToken)
    {
        // Mismo criterio que UserService: el correo se guarda en minúsculas.
        var normalizedEmail = email.Trim().ToLowerInvariant();

        var user = await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail, cancellationToken);

        if (user is null || !user.IsActive || user.PasswordHash is null)
            return null;

        var result = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (result == PasswordVerificationResult.Failed)
            return null;

        // Hash con parámetros viejos de PasswordHasher: se rehace con los actuales.
        if (result == PasswordVerificationResult.SuccessRehashNeeded)
            user.PasswordHash = _passwordHasher.HashPassword(user, password);

        user.LastAccessAt = DateTime.UtcNow;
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

        return new LoginResponseDto
        {
            Token = token,
            ExpiresAt = expiresAt,
            User = (await _userService.GetUserAsync(user.Id, cancellationToken))!
        };
    }

    // La misma llave firma el token aquí y lo valida en Program.cs.
    public static SymmetricSecurityKey SigningKey(string key) => new(Encoding.UTF8.GetBytes(key));
}
