using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DashboardApi.Models
{
    // Usuario de la plataforma. No se borra físicamente: se bloquea con IsActive = false (no puede
    // iniciar sesión y sus sesiones abiertas dejan de servir).
    //
    // PasswordHash arranca en null: el usuario define su contraseña desde el correo de
    // invitación (pendiente, ver UserService.CreateUserAsync).
    //
    // Todas las fechas se guardan en UTC.
    public class User
    {
        [Key]
        public long Id { get; set; }

        [Required]
        [MaxLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string LastName { get; set; } = string.Empty;

        // Siempre en minúsculas (lo normaliza UserService). Índice único en AppDbContext.
        [Required]
        [MaxLength(150)]
        public string Email { get; set; } = string.Empty;

        [ForeignKey("Company")]
        public long CompanyId { get; set; }
        [ForeignKey("Role")]
        public int RoleId { get; set; }

        public string? PasswordHash { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; }

        // null = nunca se ha editado.
        public DateTime? UpdatedAt { get; set; }

        // Último inicio de sesión (lo actualiza POST api/auth/login).
        public DateTime? LastAccessAt { get; set; }

        // Quién creó el registro (auditoría). Queda en null hasta que exista el login.
        [MaxLength(150)]
        public string? CreatedBy { get; set; }

        public Company Company { get; set; } = null!;
        public Role Role { get; set; } = null!;
    }
}
