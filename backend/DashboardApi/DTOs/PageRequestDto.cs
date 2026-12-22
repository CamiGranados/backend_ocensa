using System.ComponentModel.DataAnnotations;

namespace DashboardApi.DTOs;

// Query string de un listado paginado sin filtros (p.ej. GET api/users/{id}/access-history).
public class PageRequestDto
{
    // Página 1-based.
    [Range(1, 1_000_000, ErrorMessage = "page debe ser un número entre 1 y 1000000.")]
    public int Page { get; set; } = 1;

    [Range(1, 100, ErrorMessage = "pageSize debe estar entre 1 y 100.")]
    public int PageSize { get; set; } = 10;
}
