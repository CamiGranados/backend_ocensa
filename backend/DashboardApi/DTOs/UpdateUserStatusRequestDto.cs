using System.ComponentModel.DataAnnotations;

namespace DashboardApi.DTOs;

// Cuerpo de PATCH api/users/{id}/status: desbloquear (true) o bloquear (false). No hay borrado
// físico: un usuario bloqueado conserva sus datos pero no puede iniciar sesión.
public class UpdateUserStatusRequestDto
{
    [Required(ErrorMessage = "isActive es obligatorio.")]
    public bool? IsActive { get; set; }
}
