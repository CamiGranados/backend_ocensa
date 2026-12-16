namespace DashboardApi.DTOs;

// Límite operacional de una variable (GET/POST/PUT api/limits).
public class LimitResponseDto
{
    public long Id { get; set; }

    // Campo de PhysicalChemistryRecordDto (en camelCase) al que aplica el límite.
    // null = variable agregada a mano, sin gráfica asociada.
    public string? VariableKey { get; set; }

    public string VariableName { get; set; } = string.Empty;
    public decimal? MinValue { get; set; }
    public decimal? MaxValue { get; set; }

    // Fecha (UTC) en que se registraron los valores vigentes: cambia al editar.
    public DateTime DateRegistered { get; set; }
}
