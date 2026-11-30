using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DashboardApi.Models
{
    // Invitación para que un usuario defina su contraseña. El token en claro solo viaja en el
    // correo; aquí se guarda su SHA-256 (hex, 64 caracteres), así que una copia de la BD no
    // sirve para usar los enlaces.
    //
    // Válida mientras: UsedAt == null && ExpiresAt > ahora && el usuario está activo.
    // Al crear una invitación nueva, las anteriores sin usar se vencen (ExpiresAt = ahora).
    // Todas las fechas en UTC.
    public class UserInvitation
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

        [MaxLength(150)]
        public string? CreatedBy { get; set; }

        public User User { get; set; } = null!;
    }
}
