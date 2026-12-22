using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using DashboardApi.DTOs;
using DashboardApi.Models;
using DashboardApi.Services;

// Gestión de usuarios de la plataforma. No hay borrado físico: PATCH {id}/status los bloquea
// (isActive = false) o desbloquea. Un usuario bloqueado no puede iniciar sesión y las sesiones
// que tuviera abiertas dejan de servir (ver LoginService.IsSessionValidAsync).
//
// Errores (formato estándar de ASP.NET Core):
//   400 → ValidationProblemDetails; "errors" trae la propiedad con problema (FirstName, Email,
//         CompanyId, RoleId...) para que el front pinte el mensaje debajo del campo.
//   409 → ValidationProblemDetails con status 409 y errors.Email (correo ya registrado).
//   404 → ProblemDetails.
//   503 → ProblemDetails (reenvío de invitación: el servidor de correo falló).
//
// Solo administradores (listado incluido): 401 sin sesión, 403 con otro rol.
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = RoleNames.Admin)]
public class UsersController : ControllerBase
{
    private readonly IUserService _userService;
    private readonly IInvitationService _invitationService;

    public UsersController(IUserService userService, IInvitationService invitationService)
    {
        _userService = userService;
        _invitationService = invitationService;
    }

    // GET: api/users?page=1&pageSize=10&companyId=1&roleId=2&isActive=true&search=ana
    [HttpGet]
    public async Task<ActionResult<PagedResultDto<UserResponseDto>>> GetUsers(
        [FromQuery] UserListRequestDto request,
        CancellationToken cancellationToken)
    {
        var result = await _userService.GetUsersAsync(request, cancellationToken);
        return Ok(result);
    }

    // GET: api/users/5
    [HttpGet("{id:long}")]
    public async Task<ActionResult<UserResponseDto>> GetUser(long id, CancellationToken cancellationToken)
    {
        var user = await _userService.GetUserAsync(id, cancellationToken);
        return user is null ? UserNotFound() : Ok(user);
    }

    // POST: api/users
    // No recibe contraseña: se envía un correo de invitación para que el usuario la defina.
    // Si el correo falla el usuario igual queda creado (201) con invitationSent = false.
    [HttpPost]
    public async Task<ActionResult<CreateUserResponseDto>> CreateUser(
        [FromBody] UserRequestDto request,
        CancellationToken cancellationToken)
    {
        var result = await _userService.CreateUserAsync(request, cancellationToken);
        if (result.Status != UserResultStatus.Ok)
            return ToErrorResult(result.Status);

        var response = new CreateUserResponseDto { User = result.User!, InvitationSent = result.InvitationSent };
        return CreatedAtAction(nameof(GetUser), new { id = result.User!.Id }, response);
    }

    // POST: api/users/5/resend-invitation
    // Genera un enlace nuevo (el anterior deja de servir) y lo envía. 204 si se envió.
    [HttpPost("{id:long}/resend-invitation")]
    public async Task<IActionResult> ResendInvitation(long id, CancellationToken cancellationToken)
    {
        var result = await _invitationService.CreateAndSendAsync(id, cancellationToken);

        return result switch
        {
            InvitationResult.Sent => NoContent(),
            InvitationResult.UserNotFound => UserNotFound(),
            InvitationResult.PasswordAlreadySet => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "El usuario ya definió su contraseña."),
            InvitationResult.UserInactive => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "El usuario está bloqueado. Desbloquéelo antes de reenviar la invitación."),
            InvitationResult.EmailFailed => Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "No se pudo enviar el correo de invitación. Intente de nuevo más tarde."),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result, null)
        };
    }

    // PUT: api/users/5
    [HttpPut("{id:long}")]
    public async Task<ActionResult<UserResponseDto>> UpdateUser(
        long id,
        [FromBody] UserRequestDto request,
        CancellationToken cancellationToken)
    {
        var result = await _userService.UpdateUserAsync(id, request, cancellationToken);
        if (result.Status != UserResultStatus.Ok)
            return ToErrorResult(result.Status);

        return Ok(result.User);
    }

    // PATCH: api/users/5/status   { "isActive": false } bloquea, { "isActive": true } desbloquea.
    // 400 si el administrador intenta bloquearse a sí mismo (se quedaría sin acceso).
    [HttpPatch("{id:long}/status")]
    public async Task<ActionResult<UserResponseDto>> UpdateStatus(
        long id,
        [FromBody] UpdateUserStatusRequestDto request,
        CancellationToken cancellationToken)
    {
        if (request.IsActive == false && id == CurrentUserId())
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "No puede bloquear su propia cuenta.");
        }

        var result = await _userService.UpdateStatusAsync(id, request.IsActive!.Value, cancellationToken);
        if (result.Status != UserResultStatus.Ok)
            return ToErrorResult(result.Status);

        return Ok(result.User);
    }

    // GET: api/users/5/access-history?page=1&pageSize=10
    // Inicios de sesión del usuario, del más reciente al más antiguo.
    [HttpGet("{id:long}/access-history")]
    public async Task<ActionResult<PagedResultDto<UserAccessResponseDto>>> GetAccessHistory(
        long id,
        [FromQuery] PageRequestDto request,
        CancellationToken cancellationToken)
    {
        var history = await _userService.GetAccessHistoryAsync(id, request, cancellationToken);
        return history is null ? UserNotFound() : Ok(history);
    }

    // Id del administrador que hace la petición (claim "sub" del token).
    private long? CurrentUserId() =>
        long.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var userId)
            ? userId
            : null;

    private ActionResult ToErrorResult(UserResultStatus status) => status switch
    {
        UserResultStatus.NotFound => UserNotFound(),
        UserResultStatus.CompanyNotFound => FieldError(
            nameof(UserRequestDto.CompanyId), "La empresa seleccionada no existe.",
            StatusCodes.Status400BadRequest, "Hay errores de validación."),
        UserResultStatus.RoleNotFound => FieldError(
            nameof(UserRequestDto.RoleId), "El rol seleccionado no existe o está inactivo.",
            StatusCodes.Status400BadRequest, "Hay errores de validación."),
        UserResultStatus.EmailInUse => FieldError(
            nameof(UserRequestDto.Email), "Ya existe un usuario con este correo.",
            StatusCodes.Status409Conflict, "El correo ya está registrado."),
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };

    // Mismo formato que la validación automática de [ApiController], con el campo en "errors".
    private ActionResult FieldError(string field, string message, int statusCode, string title)
    {
        ModelState.AddModelError(field, message);
        return ValidationProblem(
            detail: null,
            instance: null,
            statusCode: statusCode,
            title: title,
            type: null,
            modelStateDictionary: ModelState);
    }

    private ActionResult UserNotFound() =>
        Problem(statusCode: StatusCodes.Status404NotFound, title: "Usuario no encontrado.");
}
