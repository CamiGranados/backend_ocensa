using System.ComponentModel.DataAnnotations;

namespace DashboardApi.DTOs;

// Cuerpo de PATCH api/users/{id}/status: activar (true) o desactivar (false). No hay borrado físico.
public class UpdateUserStatusRequestDto
{
    [Required(ErrorMessage = "isActive es obligatorio.")]
    public bool? IsActive { get; set; }
}
