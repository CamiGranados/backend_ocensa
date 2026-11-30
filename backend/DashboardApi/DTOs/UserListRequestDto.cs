using System.ComponentModel.DataAnnotations;

namespace DashboardApi.DTOs;

// Query string de GET api/users. Todos los filtros son opcionales.
public class UserListRequestDto
{
    // Página 1-based.
    [Range(1, 1_000_000, ErrorMessage = "page debe ser un número entre 1 y 1000000.")]
    public int Page { get; set; } = 1;

    [Range(1, 100, ErrorMessage = "pageSize debe estar entre 1 y 100.")]
    public int PageSize { get; set; } = 10;

    public long? CompanyId { get; set; }

    public int? RoleId { get; set; }

    public bool? IsActive { get; set; }

    // Busca en "nombres apellidos" y en el correo.
    [MaxLength(150, ErrorMessage = "search no puede superar 150 caracteres.")]
    public string? Search { get; set; }
}
