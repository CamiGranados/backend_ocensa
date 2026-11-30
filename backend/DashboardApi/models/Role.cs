using System.ComponentModel.DataAnnotations;

namespace DashboardApi.Models
{
    // Catálogo de roles de la plataforma: Admin, Operador, Solo lectura (ver RoleNames).
    // Un rol inactivo no se ofrece en el select del front ni se puede asignar a un usuario.
    public class Role
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(50)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(200)]
        public string? Description { get; set; }

        public bool IsActive { get; set; } = true;
    }
}
