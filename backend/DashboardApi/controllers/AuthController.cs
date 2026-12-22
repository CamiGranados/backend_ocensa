using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using DashboardApi.DTOs;
using DashboardApi.Services;

// Endpoints públicos: inicio de sesión, flujo de invitación (el usuario todavía no tiene
// contraseña) y recuperación de contraseña ("¿Olvidó su contraseña?"). Rate limiting por IP
// (política "auth" en Program.cs) para frenar intentos de adivinar contraseñas o tokens.
//
// Un token inválido —no existe, ya se usó, venció o el usuario está inactivo— responde siempre
// lo mismo: 410 Gone con code = "INVITATION_INVALID" (invitación) o "PASSWORD_RESET_INVALID"
// (recuperación), sin decir el motivo.
[ApiController]
[Route("api/[controller]")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicy)]
public class AuthController : ControllerBase
{
    public const string RateLimitPolicy = "auth";
    public const string InvitationInvalidCode = "INVITATION_INVALID";
    public const string PasswordResetInvalidCode = "PASSWORD_RESET_INVALID";
    public const string PasswordNotSetCode = "PASSWORD_NOT_SET";
    public const string UserBlockedCode = "USER_BLOCKED";

    private readonly IInvitationService _invitationService;
    private readonly ILoginService _loginService;
    private readonly IPasswordResetService _passwordResetService;
    private readonly PasswordResetQueue _passwordResetQueue;

    public AuthController(
        IInvitationService invitationService,
        ILoginService loginService,
        IPasswordResetService passwordResetService,
        PasswordResetQueue passwordResetQueue)
    {
        _invitationService = invitationService;
        _loginService = loginService;
        _passwordResetService = passwordResetService;
        _passwordResetQueue = passwordResetQueue;
    }

    // POST: api/auth/login
    // 200 con el token y el usuario; cada ingreso queda en el historial de accesos.
    // 401 si el correo o la contraseña no sirven o el usuario aún no definió su contraseña (mismo
    // mensaje en todos los casos). 403 con code = "USER_BLOCKED" si la contraseña es correcta pero
    // un administrador bloqueó la cuenta.
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponseDto>> Login(
        [FromBody] LoginRequestDto request,
        CancellationToken cancellationToken)
    {
        var result = await _loginService.LoginAsync(
            request.Email,
            request.Password,
            ClientIp(),
            Request.Headers.UserAgent.ToString(),
            cancellationToken);

        return result.Status switch
        {
            LoginStatus.Ok => Ok(result.Response),
            LoginStatus.InvalidCredentials => Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Correo o contraseña incorrectos."),
            LoginStatus.Blocked => ProblemWithCode(
                StatusCodes.Status403Forbidden,
                "Su cuenta está bloqueada. Comuníquese con el administrador de la plataforma.",
                UserBlockedCode),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result.Status, null)
        };
    }

    // GET: api/auth/invitation?token=...
    [HttpGet("invitation")]
    public async Task<ActionResult<InvitationResponseDto>> GetInvitation(
        [FromQuery] string? token,
        CancellationToken cancellationToken)
    {
        var invitation = await _invitationService.GetInvitationAsync(token ?? string.Empty, cancellationToken);
        return invitation is null ? InvitationInvalid() : Ok(invitation);
    }

    // POST: api/auth/set-password
    // 400 si la contraseña no cumple las reglas (ValidationProblemDetails), 410 si el token no
    // sirve, 204 si quedó guardada.
    [HttpPost("set-password")]
    public async Task<IActionResult> SetPassword(
        [FromBody] SetPasswordRequestDto request,
        CancellationToken cancellationToken)
    {
        var ok = await _invitationService.SetPasswordAsync(request.Token, request.Password, cancellationToken);
        return ok ? NoContent() : InvitationInvalid();
    }

    // POST: api/auth/forgot-password
    // 202 si el correo es de un usuario activo con contraseña o si no está registrado (misma
    // respuesta: no se revela qué correos activos hay); el enlace sale en segundo plano
    // (PasswordResetWorker). 403 con code = "USER_BLOCKED" si la cuenta está bloqueada y 409 con
    // code = "PASSWORD_NOT_SET" si aún no creó su contraseña (debe usar la invitación): esas dos
    // sí revelan que el correo existe, decisión de producto. 400 si el formato no es válido.
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(
        [FromBody] ForgotPasswordRequestDto request,
        CancellationToken cancellationToken)
    {
        var eligibility = await _passwordResetService.CheckAsync(request.Email, cancellationToken);

        switch (eligibility)
        {
            case PasswordResetEligibility.Blocked:
                return ProblemWithCode(
                    StatusCodes.Status403Forbidden,
                    "No se puede recuperar la contraseña porque su usuario se encuentra bloqueado. " +
                    "Comuníquese con el administrador de la plataforma.",
                    UserBlockedCode);
            case PasswordResetEligibility.PasswordNotSet:
                return ProblemWithCode(
                    StatusCodes.Status409Conflict,
                    "Su usuario aún no ha terminado el proceso de creación. " +
                    "Solicite al administrador el enlace para crear su contraseña.",
                    PasswordNotSetCode);
            case PasswordResetEligibility.Eligible:
                _passwordResetQueue.Enqueue(new PasswordResetRequest(request.Email, ClientIp()));
                break;
        }

        return Accepted();
    }

    // GET: api/auth/reset-password?token=...
    // 200 con el nombre y el correo si el enlace sirve; 410 si no.
    [HttpGet("reset-password")]
    public async Task<ActionResult<PasswordResetResponseDto>> GetPasswordReset(
        [FromQuery] string? token,
        CancellationToken cancellationToken)
    {
        var reset = await _passwordResetService.GetAsync(token ?? string.Empty, cancellationToken);
        return reset is null ? PasswordResetInvalid() : Ok(reset);
    }

    // PUT: api/auth/reset-password
    // Actualiza la contraseña de un usuario que ya tenía una. 400 si no cumple las reglas
    // (ValidationProblemDetails), 410 si el enlace no sirve, 204 si quedó actualizada.
    [HttpPut("reset-password")]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordRequestDto request,
        CancellationToken cancellationToken)
    {
        var ok = await _passwordResetService.ResetPasswordAsync(request.Token, request.Password, cancellationToken);
        return ok ? NoContent() : PasswordResetInvalid();
    }

    // IP del cliente en texto (IPv4 si llegó como IPv6 mapeada), para auditoría.
    private string? ClientIp()
    {
        var ip = HttpContext.Connection.RemoteIpAddress;
        if (ip is { IsIPv4MappedToIPv6: true })
            ip = ip.MapToIPv4();
        return ip?.ToString();
    }

    private ObjectResult InvitationInvalid() => ProblemWithCode(
        StatusCodes.Status410Gone,
        "El enlace de invitación no es válido o ya venció.",
        InvitationInvalidCode);

    private ObjectResult PasswordResetInvalid() => ProblemWithCode(
        StatusCodes.Status410Gone,
        "El enlace para restablecer la contraseña no es válido o ya venció.",
        PasswordResetInvalidCode);

    // ProblemDetails con un "code" que el front puede comparar sin depender del texto.
    private ObjectResult ProblemWithCode(int statusCode, string title, string code)
    {
        var problem = ProblemDetailsFactory.CreateProblemDetails(HttpContext, statusCode: statusCode, title: title);
        problem.Extensions["code"] = code;

        return new ObjectResult(problem) { StatusCode = statusCode };
    }
}
