using System.ComponentModel.DataAnnotations;

namespace DashboardApi.DTOs;

// Cuerpo de POST api/auth/login.
public class LoginRequestDto
{
    [Required(ErrorMessage = "El correo es obligatorio.")]
    [MaxLength(150, ErrorMessage = "Correo o contraseña incorrectos.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [MaxLength(128, ErrorMessage = "Correo o contraseña incorrectos.")]
    public string Password { get; set; } = string.Empty;
}
