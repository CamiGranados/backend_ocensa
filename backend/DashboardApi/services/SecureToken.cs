using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace DashboardApi.Services;

// Tokens de un solo uso de los enlaces que van por correo (invitación y recuperación de
// contraseña). El token en claro solo viaja en el correo; en BD se guarda su SHA-256 en hex
// (64 caracteres), así que una copia de la BD no sirve para usar los enlaces.
public static class SecureToken
{
    // Los nuestros tienen 43 caracteres: uno más largo se descarta sin consultar la BD.
    private const int MaxLength = 200;

    // 32 bytes aleatorios → Base64Url (43 caracteres, seguros en una URL).
    public static string Generate() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    public static string HashHex(string token) => Convert.ToHexString(Hash(token));

    // ¿Vale la pena buscarlo en la BD?
    public static bool IsWellFormed(string? token) =>
        !string.IsNullOrWhiteSpace(token) && token.Length <= MaxLength;

    // La búsqueda ya es por hash (no por el token en claro), lo que por sí solo impide medir
    // tiempos para adivinarlo; esta comparación en tiempo constante es una segunda verificación.
    public static bool Matches(string storedHashHex, string token) =>
        CryptographicOperations.FixedTimeEquals(Convert.FromHexString(storedHashHex), Hash(token));

    private static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));
}
