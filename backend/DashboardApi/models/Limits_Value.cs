using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;


namespace DashboardApi.Models
{
    // Limite operacional (min/max) de una variable. Nombre y clave unicos (ver AppDbContext).
    public class Limits_Value
    {
        [Key]
        public long Id { get; set; }

        // Campo de PhysicalChemistryRecordDto en camelCase ("temperatureC", "h2S"...): enlaza el
        // limite con su grafica en el front. null = variable agregada a mano, sin grafica.
        [MaxLength(50)]
        public string? VariableKey { get; set; }

        [MaxLength(100)]
        public string VariableName { get; set; } = string.Empty;
        public decimal? MinValue { get; set; }
        public decimal? MaxValue { get; set; }

        // Cuando se registraron los valores vigentes (UTC): se actualiza al editar.
        public DateTime DateRegistered { get; set; } = DateTime.UtcNow;
    }
}