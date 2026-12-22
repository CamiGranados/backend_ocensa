using System.ComponentModel.DataAnnotations;

namespace DashboardApi.DTOs;

// Cuerpo de POST api/auth/forgot-password. Mismo formato de correo que el alta de usuarios.
public class ForgotPasswordRequestDto
{
    [Required(ErrorMessage = "El correo es obligatorio.")]
    [MaxLength(150, ErrorMessage = "El correo no puede superar 150 caracteres.")]
    [RegularExpression(UserRequestDto.EmailPattern, ErrorMessage = "Ingrese un correo válido (usuario@empresa.com).")]
    public string Email { get; set; } = string.Empty;
}
