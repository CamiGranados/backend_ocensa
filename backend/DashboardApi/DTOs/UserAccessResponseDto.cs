namespace DashboardApi.DTOs;

// Un inicio de sesión del historial (GET api/users/{id}/access-history).
public class UserAccessResponseDto
{
    public long Id { get; set; }

    // UTC (el JSON sale con "Z").
    public DateTime AccessedAt { get; set; }

    // null si el servidor no la conoce.
    public string? IpAddress { get; set; }

    // Encabezado User-Agent tal cual; el front lo resume ("Chrome · Windows").
    public string? UserAgent { get; set; }
}
