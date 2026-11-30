using System.ComponentModel.DataAnnotations;

namespace DashboardApi.DTOs;

// Cuerpo de POST api/auth/set-password. Las reglas son las mismas que muestra la vista
// "Crear tu contraseña" del front (set-password.config.ts).
public class SetPasswordRequestDto
{
    [Required(ErrorMessage = "Falta el token de invitación.")]
    [MaxLength(200, ErrorMessage = "El token de invitación no es válido.")]
    public string Token { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [MinLength(8, ErrorMessage = "La contraseña debe tener al menos 8 caracteres.")]
    [MaxLength(128, ErrorMessage = "La contraseña no puede superar 128 caracteres.")]
    [PasswordPolicy]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Confirme la contraseña.")]
    [Compare(nameof(Password), ErrorMessage = "Las contraseñas no coinciden.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

// Mayúscula, minúscula, número y carácter especial. Es un atributo de propiedad (y no
// IValidatableObject, que solo corre si todo lo demás pasó) para que estos errores se reporten
// junto con los otros, p.ej. aunque las contraseñas no coincidan.
[AttributeUsage(AttributeTargets.Property)]
public sealed class PasswordPolicyAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        // El vacío lo reporta [Required].
        if (value is not string password || password.Length == 0)
            return ValidationResult.Success;

        var missing = new List<string>();
        if (!password.Any(char.IsUpper)) missing.Add("una mayúscula");
        if (!password.Any(char.IsLower)) missing.Add("una minúscula");
        if (!password.Any(c => c is >= '0' and <= '9')) missing.Add("un número");
        if (!password.Any(IsSpecial)) missing.Add("un carácter especial");

        if (missing.Count == 0)
            return ValidationResult.Success;

        var list = missing.Count == 1
            ? missing[0]
            : $"{string.Join(", ", missing.Take(missing.Count - 1))} y {missing[^1]}";
        var members = validationContext.MemberName is { } name ? new[] { name } : null;
        return new ValidationResult($"La contraseña debe tener al menos {list}.", members);
    }

    // Especial = ni letra, ni número, ni espacio (!, @, #, -, _, ., etc.).
    private static bool IsSpecial(char c) => !char.IsLetterOrDigit(c) && !char.IsWhiteSpace(c);
}
