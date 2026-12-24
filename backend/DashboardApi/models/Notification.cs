using System.ComponentModel.DataAnnotations;

namespace DashboardApi.Models
{
    // Aviso para un usuario: la campana del topbar (GET api/notifications). Hoy hay dos casos:
    //   - Un Operador envía una actualización de datos: una fila por cada Admin activo (así cada
    //     uno marca la suya como leída).
    //   - Un Admin la aprueba o rechaza: una fila para el Operador que la envió, con el resultado.
    // ReadAt null = sin leer. Fechas en UTC.
    public class Notification
    {
        [Key]
        public long Id { get; set; }

        // Destinatario.
        public long UserId { get; set; }

        [Required]
        [MaxLength(500)]
        public string Message { get; set; } = string.Empty;

        // Solicitud que hay que revisar (null si el aviso no viene de una).
        public long? DataChangeRequestId { get; set; }

        public DateTime CreatedAt { get; set; }

        public DateTime? ReadAt { get; set; }

        public User User { get; set; } = null!;
        public DataChangeRequest? DataChangeRequest { get; set; }
    }
}
