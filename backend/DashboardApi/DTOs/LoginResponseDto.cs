namespace DashboardApi.DTOs;

// Respuesta de POST api/auth/login. El front manda el token en cada petición:
//   Authorization: Bearer {token}
// User.RoleName decide qué mostrar (Admin, Operador, Solo lectura); el backend lo vuelve a
// comprobar en cada endpoint.
public class LoginResponseDto
{
    public string Token { get; set; } = string.Empty;

    // UTC. Después de esta hora el backend responde 401 y hay que volver a iniciar sesión.
    public DateTime ExpiresAt { get; set; }

    public UserResponseDto User { get; set; } = null!;
}
