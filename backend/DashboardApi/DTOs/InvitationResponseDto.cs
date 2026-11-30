namespace DashboardApi.DTOs;

// Respuesta de GET api/auth/invitation cuando el token es válido: lo justo para saludar al
// usuario y mostrar su correo (de solo lectura) en la vista "Crear tu contraseña".
public class InvitationResponseDto
{
    public string FirstName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}
