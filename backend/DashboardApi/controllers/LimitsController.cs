using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using DashboardApi.DTOs;
using DashboardApi.Models;
using DashboardApi.Services;

// Límites operacionales (mínimo y máximo) de las variables. Los consultan la vista "Límites
// operacionales" y las gráficas de la vista Fisicoquímica.
//
// Errores (formato estándar de ASP.NET Core):
//   400 → ValidationProblemDetails; "errors" trae la propiedad con problema.
//   409 → ValidationProblemDetails con status 409 y errors.VariableName (variable ya registrada).
//   404 → ProblemDetails.
//
// GET: cualquier usuario con sesión (las gráficas de Fisicoquímica lo necesitan).
// POST y PUT: solo Admin (403 para Operador y Solo lectura).
[ApiController]
[Route("api/[controller]")]
public class LimitsController : ControllerBase
{
    private readonly ILimitsService _limitsService;

    public LimitsController(ILimitsService limitsService)
    {
        _limitsService = limitsService;
    }

    // GET: api/limits
    [HttpGet]
    public async Task<ActionResult<IEnumerable<LimitResponseDto>>> GetLimits(CancellationToken cancellationToken)
    {
        return Ok(await _limitsService.GetLimitsAsync(cancellationToken));
    }

    // POST: api/limits
    [HttpPost]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ActionResult<LimitResponseDto>> CreateLimit(
        [FromBody] LimitRequestDto request,
        CancellationToken cancellationToken)
    {
        var result = await _limitsService.CreateLimitAsync(request, cancellationToken);
        if (result.Status != LimitResultStatus.Ok)
            return ToErrorResult(result.Status);

        return StatusCode(StatusCodes.Status201Created, result.Limit);
    }

    // PUT: api/limits/5
    [HttpPut("{id:long}")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ActionResult<LimitResponseDto>> UpdateLimit(
        long id,
        [FromBody] LimitRequestDto request,
        CancellationToken cancellationToken)
    {
        var result = await _limitsService.UpdateLimitAsync(id, request, cancellationToken);
        if (result.Status != LimitResultStatus.Ok)
            return ToErrorResult(result.Status);

        return Ok(result.Limit);
    }

    private ActionResult ToErrorResult(LimitResultStatus status)
    {
        switch (status)
        {
            case LimitResultStatus.NotFound:
                return Problem(statusCode: StatusCodes.Status404NotFound, title: "Límite no encontrado.");

            case LimitResultStatus.VariableInUse:
                ModelState.AddModelError(
                    nameof(LimitRequestDto.VariableName), "Ya existe un límite para esta variable.");
                return ValidationProblem(
                    detail: null,
                    instance: null,
                    statusCode: StatusCodes.Status409Conflict,
                    title: "La variable ya está registrada.",
                    type: null,
                    modelStateDictionary: ModelState);

            default:
                throw new ArgumentOutOfRangeException(nameof(status), status, null);
        }
    }
}
