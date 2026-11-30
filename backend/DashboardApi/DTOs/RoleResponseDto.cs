namespace DashboardApi.DTOs;

// Opción del select "Rol" del front (GET api/roles).
public class RoleResponseDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
