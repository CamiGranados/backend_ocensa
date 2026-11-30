using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using DashboardApi.DTOs;
using DashboardApi.Services;

// Endpoints públicos del flujo de invitación (el usuario todavía no tiene contraseña).
// Rate limiting por IP (política "auth" en Program.cs) para frenar intentos de adivinar tokens.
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

    public AuthController(IInvitationService invitationService)
    {
        _invitationService = invitationService;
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
