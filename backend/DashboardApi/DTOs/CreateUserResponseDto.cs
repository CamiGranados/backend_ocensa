namespace DashboardApi.DTOs;

// Respuesta de POST api/users. El usuario se guarda aunque el correo de invitación falle:
// InvitationSent = false indica que hay que reenviarla (POST api/users/{id}/resend-invitation).
public class CreateUserResponseDto
{
    public UserResponseDto User { get; set; } = null!;
    public bool InvitationSent { get; set; }
}
