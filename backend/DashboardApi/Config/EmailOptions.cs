namespace DashboardApi.Config
{
    // Sección "Email" de appsettings: conexión al servidor SMTP.
    // Username y Password NO van en appsettings: se leen de User Secrets (desarrollo) o de
    // variables de entorno Email__Username / Email__Password (producción).
    public class EmailOptions
    {
        public string Host { get; set; } = string.Empty;
        public int Port { get; set; } = 587;

        // true: TLS (puerto 465 → TLS implícito; cualquier otro → STARTTLS obligatorio).
        // false: sin cifrado (solo para Mailpit/smtp4dev en local).
        public bool UseSsl { get; set; } = true;

        public string From { get; set; } = string.Empty;
        public string FromName { get; set; } = string.Empty;

        public string? Username { get; set; }
        public string? Password { get; set; }
    }
}
