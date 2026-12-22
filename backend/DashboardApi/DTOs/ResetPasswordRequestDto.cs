using System.ComponentModel.DataAnnotations;

namespace DashboardApi.DTOs;

// Cuerpo de PUT api/auth/reset-password. Mismas reglas de contraseña que SetPasswordRequestDto
// (y que la vista del front, set-password.config.ts).
public class ResetPasswordRequestDto
{
    [Required(ErrorMessage = "Falta el token del enlace.")]
    [MaxLength(200, ErrorMessage = "El enlace no es válido.")]
    public string Token { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [MinLength(8, ErrorMessage = "La contraseña debe tener al menos 8 caracteres.")]
    [MaxLength(128, ErrorMessage = "La contraseña no puede superar 128 caracteres.")]
    [PasswordPolicy]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Confirme la contraseña.")]
    [Compare(nameof(Password), ErrorMessage = "Las contraseñas no coinciden.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
