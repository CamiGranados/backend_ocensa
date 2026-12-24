namespace DashboardApi.DTOs;

// GET api/notifications: avisos del usuario de la sesión, más recientes primero.
public class NotificationsResponseDto
{
    // Sin leer (en total, no solo entre las que vienen en Items): el número de la campana.
    public int UnreadCount { get; set; }

    public List<NotificationDto> Items { get; set; } = new();
}

public class NotificationDto
{
    public long Id { get; set; }

    public string Message { get; set; } = string.Empty;

    // UTC (el JSON sale con "Z").
    public DateTime CreatedAt { get; set; }

    // null = sin leer.
    public DateTime? ReadAt { get; set; }

    // Solicitud a revisar y su estado actual ("Pendiente", "Aprobada", "Rechazada").
    public long? DataChangeRequestId { get; set; }

    public string? RequestStatus { get; set; }
}
