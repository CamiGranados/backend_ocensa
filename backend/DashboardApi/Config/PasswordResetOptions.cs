namespace DashboardApi.Config
{
    // Sección "PasswordReset" de appsettings: enlace de "¿Olvidó su contraseña?"
    // (Templates/Emails/PasswordResetEmail.html). La URL del front y el nombre de la app se toman
    // de la sección "Invitations" (InvitationOptions), para no repetirlos.
    public class PasswordResetOptions
    {
        // Corto a propósito: quien tenga el enlace puede cambiar la contraseña de la cuenta.
        public int ExpirationMinutes { get; set; } = 60;

        // Tiempo mínimo entre dos correos al mismo usuario: evita que alguien le llene la bandeja
        // pidiendo enlaces con su correo. Mientras tanto sigue sirviendo el último que se envió.
        public int CooldownSeconds { get; set; } = 60;
    }
}
