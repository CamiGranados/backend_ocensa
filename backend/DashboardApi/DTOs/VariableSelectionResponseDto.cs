namespace DashboardApi.DTOs;

// Justifica estadísticamente las variables del boxplot de biocide-control: qué tan distinto es
// el valor de cada una entre las ventanas controladas y las no controladas del tanque.
public class VariableSelectionResponseDto
{
    // Ventanas evaluadas de cada grupo (las que no tienen dato de bacteria no cuentan).
    public int ControlledWindows { get; init; }
    public int NotControlledWindows { get; init; }

    // Una variable es significativa si su PValue es menor que este valor.
    public double SignificanceLevel { get; init; }

    // Mínimo de datos que debe tener cada grupo para calcular el PValue.
    public int MinGroupSize { get; init; }

    // De mayor a menor evidencia (PValue ascendente); las que no se pudieron evaluar, al final.
    public required List<VariableSignificanceDto> Variables { get; init; }
}

public class VariableSignificanceDto
{
    // Misma clave y etiqueta que BiocideControlVariableDto.
    public required string Variable { get; init; }
    public required string Label { get; init; }

    // Datos usados de cada grupo: los mismos del boxplot (sin nulos ni valores <= 0),
    // salvo los BSW > 20 %, que aquí se descartan por ser error de captura.
    public int ControlledCount { get; init; }
    public int NotControlledCount { get; init; }

    public decimal? ControlledMean { get; init; }
    public decimal? NotControlledMean { get; init; }

    // ControlledMean - NotControlledMean.
    public decimal? Difference { get; init; }

    // U del grupo controlado y p bilateral (U de Mann-Whitney). Null si algún grupo no llega a
    // MinGroupSize o si todos los valores son iguales.
    public double? UStatistic { get; init; }
    public double? PValue { get; init; }

    // Null si no hay PValue.
    public bool? Significant { get; init; }
}
