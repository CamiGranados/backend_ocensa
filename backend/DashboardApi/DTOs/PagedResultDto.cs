namespace DashboardApi.DTOs;

// Una página de resultados + el total de registros que cumplen los filtros (para el paginador).
public class PagedResultDto<T>
{
    public List<T> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}
