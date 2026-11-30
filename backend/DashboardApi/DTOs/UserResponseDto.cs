namespace DashboardApi.DTOs;

// Usuario tal como lo ve el front (listado y detalle). Nunca incluye PasswordHash.
// Las fechas van en UTC (el JSON sale con "Z").
public class UserResponseDto
{
    public long Id { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    public long CompanyId { get; set; }
    public string CompanyName { get; set; } = string.Empty;

    public int RoleId { get; set; }
    public string RoleName { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    // false = todavía no definió su contraseña (invitación pendiente). Nunca se expone el hash.
    public bool HasPassword { get; set; }

    // null = nunca ha iniciado sesión (hoy siempre, hasta que exista el login).
    public DateTime? LastAccessAt { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? CreatedBy { get; set; }
}
