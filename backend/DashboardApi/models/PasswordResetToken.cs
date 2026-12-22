using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DashboardApi.Models
{
    // Enlace de "¿Olvidó su contraseña?" (POST api/auth/forgot-password). Tabla aparte de
    // UserInvitation a propósito: un enlace de invitación no sirve para restablecer y viceversa.
    // Como en las invitaciones, aquí va solo el SHA-256 del token (ver SecureToken).
    //
    // Válido mientras: UsedAt == null && ExpiresAt > ahora && el usuario está activo.
    // Al pedir uno nuevo, o al usar uno, los demás sin usar del usuario se vencen (ExpiresAt = ahora).
    // Todas las fechas en UTC.
    public class PasswordResetToken
    {
        [Key]
        public long Id { get; set; }

        [ForeignKey("User")]
        public long UserId { get; set; }

        [Required]
        [MaxLength(64)]
        public string TokenHash { get; set; } = string.Empty;

        public DateTime ExpiresAt { get; set; }
        public DateTime? UsedAt { get; set; }
        public DateTime CreatedAt { get; set; }

        // IP desde la que se pidió (auditoría). 45 = IPv6 más largo en texto, como UserAccessLog.
        [MaxLength(45)]
        public string? RequestedFromIp { get; set; }

        public User User { get; set; } = null!;
    }
}
