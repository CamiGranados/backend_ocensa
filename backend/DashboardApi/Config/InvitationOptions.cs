namespace DashboardApi.Config
{
    // Sección "Invitations" de appsettings: enlace del correo de invitación y datos de marca
    // que se pintan en la plantilla (Templates/Emails/InvitationEmail.html).
    public class InvitationOptions
    {
        // URL pública del front, sin "/" final. El enlace queda {FrontendBaseUrl}/crear-contrasena?token=...
        public string FrontendBaseUrl { get; set; } = string.Empty;

        public int ExpirationHours { get; set; } = 48;

        public string AppName { get; set; } = "CIC Analytics";
    }
}
