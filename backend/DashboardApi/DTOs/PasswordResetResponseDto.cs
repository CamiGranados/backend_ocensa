namespace DashboardApi.DTOs;

// Respuesta de GET api/auth/reset-password cuando el token es válido: lo justo para saludar al
// usuario y mostrar su correo (de solo lectura) en la vista "Restablece tu contraseña".
public class PasswordResetResponseDto
{
    public string FirstName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}
