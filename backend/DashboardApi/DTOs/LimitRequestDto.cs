using System.ComponentModel.DataAnnotations;

namespace DashboardApi.DTOs;

// Cuerpo de POST api/limits (alta) y de PUT api/limits/{id} (edición).
// Las reglas son las mismas del modal de límites del front.
public class LimitRequestDto : IValidatableObject
{
    [Required(ErrorMessage = "La variable es obligatoria.")]
    [MaxLength(100, ErrorMessage = "La variable no puede superar 100 caracteres.")]
    public string VariableName { get; set; } = string.Empty;

    [Required(ErrorMessage = "El límite mínimo es obligatorio.")]
    [Range(-999_999_999d, 999_999_999d, ErrorMessage = "El límite mínimo está fuera del rango permitido.")]
    public decimal? MinValue { get; set; }

    [Required(ErrorMessage = "El límite máximo es obligatorio.")]
    [Range(-999_999_999d, 999_999_999d, ErrorMessage = "El límite máximo está fuera del rango permitido.")]
    public decimal? MaxValue { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (MinValue >= MaxValue)
            yield return new ValidationResult(
                "El límite máximo debe ser mayor que el mínimo.", new[] { nameof(MaxValue) });
    }
}
