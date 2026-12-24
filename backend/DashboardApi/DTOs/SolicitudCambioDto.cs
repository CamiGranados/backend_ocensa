namespace DashboardApi.DTOs;

// Solicitud de actualización de datos (GET api/LoadFile/solicitudes/{id}). El Excel se baja
// aparte con GET api/LoadFile/solicitudes/{id}/archivo.
public class SolicitudCambioDto
{
    public long Id { get; set; }

    public string FileName { get; set; } = string.Empty;

    // "12 registro(s) a modificar y 0 a agregar" (calculado al enviarla).
    public string Summary { get; set; } = string.Empty;

    // "Pendiente", "Aprobada" o "Rechazada".
    public string Status { get; set; } = string.Empty;

    // UTC (el JSON sale con "Z").
    public DateTime RequestedAt { get; set; }

    public string RequestedByName { get; set; } = string.Empty;

    public string RequestedByEmail { get; set; } = string.Empty;

    public DateTime? ReviewedAt { get; set; }

    public string? ReviewedByName { get; set; }

    // Resultado al aprobar o motivo del rechazo.
    public string? ReviewComment { get; set; }
}

// GET api/LoadFile/solicitudes/{id}/cambios: "antes → después" de la solicitud frente a los
// datos de hoy. Solo las celdas que cambian, ordenadas por tanque, fecha, origen y punto.
public class CambiosSolicitudDto
{
    // Cambios en total; Cambios trae como máximo los primeros 5.000.
    public int Total { get; set; }

    public List<CambioDto> Cambios { get; set; } = new();
}

public class CambioDto
{
    public string Origen { get; set; } = string.Empty;

    public string Tanque { get; set; } = string.Empty;

    // "dd/MM/yyyy" (Fecha_Análisis del día).
    public string Fecha { get; set; } = string.Empty;

    // Facilidad (punto de muestreo); vacío si el campo es del día (datos operativos).
    public string Punto { get; set; } = string.Empty;

    // Nombre de la columna del Excel, p. ej. "BSR (bact/ml)".
    public string Campo { get; set; } = string.Empty;

    // Valor guardado hoy y el que quedaría, como texto (coma decimal); null = vacío.
    public string? Antes { get; set; }

    public string? Despues { get; set; }

    // true = registro que no existía (punto de muestreo o fisicoquímico nuevo): no hay "antes".
    public bool Agregado { get; set; }
}

// Cuerpo de POST api/LoadFile/solicitudes/{id}/rechazar. El motivo es opcional.
public class RechazoSolicitudDto
{
    [System.ComponentModel.DataAnnotations.MaxLength(500)]
    public string? Motivo { get; set; }
}
