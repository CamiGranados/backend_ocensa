using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DashboardApi.Models
{
    // Un inicio de sesión exitoso (lo escribe POST api/auth/login). Los intentos fallidos no se
    // guardan. Se consulta con GET api/users/{id}/access-history. Fecha en UTC.
    public class UserAccessLog
    {
        [Key]
        public long Id { get; set; }

        [ForeignKey("User")]
        public long UserId { get; set; }

        public DateTime AccessedAt { get; set; }

        // IPv4 o IPv6 (máx. 45 caracteres). null si el servidor no la conoce.
        [MaxLength(45)]
        public string? IpAddress { get; set; }

        // Navegador tal como lo reporta (encabezado User-Agent), recortado a 512.
        [MaxLength(512)]
        public string? UserAgent { get; set; }

        public User User { get; set; } = null!;
    }
}
