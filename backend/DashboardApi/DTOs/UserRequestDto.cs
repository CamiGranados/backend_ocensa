using System.ComponentModel.DataAnnotations;

namespace DashboardApi.DTOs;

// Cuerpo de POST api/users (alta) y de PUT api/users/{id} (edición).
// No lleva contraseña: el usuario la define desde el correo de invitación.
// Las reglas son las mismas del modal "Registrar Nuevo Usuario" del front.
public class UserRequestDto
{
    // Mismo patrón que el front (shared/validators/correo.validator.ts).
    public const string EmailPattern = @"(?i)^[a-z0-9._%+-]+@[a-z0-9-]+(\.[a-z0-9-]+)*\.[a-z]{2,}$";

    [Required(ErrorMessage = "Los nombres son obligatorios.")]
    [MaxLength(100, ErrorMessage = "Los nombres no pueden superar 100 caracteres.")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Los apellidos son obligatorios.")]
    [MaxLength(100, ErrorMessage = "Los apellidos no pueden superar 100 caracteres.")]
    public string LastName { get; set; } = string.Empty;

    [Required(ErrorMessage = "El correo es obligatorio.")]
    [MaxLength(150, ErrorMessage = "El correo no puede superar 150 caracteres.")]
    [RegularExpression(EmailPattern, ErrorMessage = "Ingrese un correo válido (usuario@empresa.com).")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "La empresa es obligatoria.")]
    public long? CompanyId { get; set; }

    [Required(ErrorMessage = "El rol es obligatorio.")]
    public int? RoleId { get; set; }
}
