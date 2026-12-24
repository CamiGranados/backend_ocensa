using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using DashboardApi.Data;
using DashboardApi.DTOs;
using DashboardApi.Services;

// Notificaciones del usuario de la sesión: la campana del topbar. Cada usuario ve y marca solo
// las suyas (cualquier rol con sesión; hoy reciben los Admin y los Operadores, ver
// LoadFileController).
[ApiController]
[Route("api/[controller]")]
public class NotificationsController : ControllerBase
{
    // Las más recientes; la campana no pagina.
    private const int MaxItems = 30;

    private readonly AppDbContext _db;

    public NotificationsController(AppDbContext db)
    {
        _db = db;
    }

    // GET: api/notifications
    [HttpGet]
    public async Task<ActionResult<NotificationsResponseDto>> GetNotifications(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        var mias = _db.Notifications.AsNoTracking().Where(n => n.UserId == userId);

        var items = await mias
            .OrderByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.Id)
            .Take(MaxItems)
            .Select(n => new NotificationDto
            {
                Id = n.Id,
                Message = n.Message,
                CreatedAt = n.CreatedAt,
                ReadAt = n.ReadAt,
                DataChangeRequestId = n.DataChangeRequestId,
                RequestStatus = n.DataChangeRequest == null ? null : n.DataChangeRequest.Status,
            })
            .ToListAsync(cancellationToken);

        return Ok(new NotificationsResponseDto
        {
            UnreadCount = await mias.CountAsync(n => n.ReadAt == null, cancellationToken),
            Items = items,
        });
    }

    // POST: api/notifications/5/read   (204; no cambia nada si ya estaba leída)
    // 404 si no existe o es de otro usuario.
    [HttpPost("{id:long}/read")]
    public async Task<IActionResult> MarkAsRead(long id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var notificacion = await _db.Notifications
            .FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId, cancellationToken);
        if (notificacion is null)
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Notificación no encontrada.");

        if (notificacion.ReadAt is null)
        {
            notificacion.ReadAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }
        return NoContent();
    }
}
