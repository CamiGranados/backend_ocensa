using System.ComponentModel.DataAnnotations;

namespace DashboardApi.Models
{
    // "Actualización de datos" enviada por un Operador. No toca los datos: el Excel queda
    // guardado tal cual y solo se aplica cuando un Admin la aprueba
    // (POST api/LoadFile/solicitudes/{id}/aprobar), con las mismas reglas de POST
    // api/LoadFile/actualizar y sobre los datos como estén en ese momento.
    // Relaciones (Restrict) en AppDbContext. Fechas en UTC.
    public class DataChangeRequest
    {
        [Key]
        public long Id { get; set; }

        public long RequestedByUserId { get; set; }

        public DateTime RequestedAt { get; set; }

        [Required]
        [MaxLength(260)]
        public string FileName { get; set; } = string.Empty;

        // El .xlsx completo (uno por solicitud).
        [Required]
        public byte[] FileContent { get; set; } = Array.Empty<byte>();

        // Lo que el archivo cambiaba al enviarlo, p. ej. "12 registro(s) a modificar y 0 a agregar".
        [Required]
        [MaxLength(300)]
        public string Summary { get; set; } = string.Empty;

        // Ver DataChangeRequestStatus.
        [Required]
        [MaxLength(20)]
        public string Status { get; set; } = DataChangeRequestStatus.Pending;

        // Admin que la aprobó o rechazó; null mientras esté pendiente.
        public long? ReviewedByUserId { get; set; }

        public DateTime? ReviewedAt { get; set; }

        // Al aprobar: el resultado de aplicar el archivo. Al rechazar: el motivo (opcional).
        [MaxLength(500)]
        public string? ReviewComment { get; set; }

        // Dos Admin aprobando a la vez: el segundo recibe 409 en vez de aplicar el archivo otra vez.
        [Timestamp]
        public byte[] RowVersion { get; set; } = null!;

        public User RequestedBy { get; set; } = null!;
        public User? ReviewedBy { get; set; }
    }

    public static class DataChangeRequestStatus
    {
        public const string Pending = "Pendiente";
        public const string Approved = "Aprobada";
        public const string Rejected = "Rechazada";
    }
}
