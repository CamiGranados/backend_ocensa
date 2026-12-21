using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using DashboardApi.DTOs;
using DashboardApi.Services;

// Endpoints públicos: inicio de sesión y flujo de invitación (el usuario todavía no tiene
// contraseña). Rate limiting por IP (política "auth" en Program.cs) para frenar intentos de
// adivinar contraseñas o tokens.
//
// Un token inválido —no existe, ya se usó, venció o el usuario está inactivo— responde siempre
// lo mismo: 410 Gone con code = "INVITATION_INVALID", sin decir el motivo.
[ApiController]
[Route("api/[controller]")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicy)]
public class AuthController : ControllerBase
{
    public const string RateLimitPolicy = "auth";
    public const string InvitationInvalidCode = "INVITATION_INVALID";

    private readonly IInvitationService _invitationService;
    private readonly ILoginService _loginService;

    public AuthController(IInvitationService invitationService, ILoginService loginService)
    {
        _invitationService = invitationService;
        _loginService = loginService;
    }

    // POST: api/auth/login
    // 200 con el token y el usuario. 401 si el correo o la contraseña no sirven, el usuario está
    // inactivo o aún no definió su contraseña: mismo mensaje en todos los casos.
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponseDto>> Login(
        [FromBody] LoginRequestDto request,
        CancellationToken cancellationToken)
    {
        var response = await _loginService.LoginAsync(request.Email, request.Password, cancellationToken);
        return response is null
            ? Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Correo o contraseña incorrectos.")
            : Ok(response);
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

    private ObjectResult InvitationInvalid()
    {
        var problem = ProblemDetailsFactory.CreateProblemDetails(
            HttpContext,
            statusCode: StatusCodes.Status410Gone,
            title: "El enlace de invitación no es válido o ya venció.");
        problem.Extensions["code"] = InvitationInvalidCode;

        return new ObjectResult(problem) { StatusCode = StatusCodes.Status410Gone };
    }
}
