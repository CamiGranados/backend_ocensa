namespace DashboardApi.Config
{
    // Sección "Jwt" de appsettings: token que devuelve POST api/auth/login.
    // Key NO va en appsettings: en local por user-secrets y en el servidor por la variable de
    // entorno Jwt__Key. Program.cs no arranca si falta o tiene menos de 32 caracteres.
    public class JwtOptions
    {
        public string Issuer { get; set; } = "CIC Analytics";

        public string Audience { get; set; } = "CIC Analytics";

        public string Key { get; set; } = string.Empty;

        // Duración de la sesión. Un cambio de rol o una desactivación aplica al volver a entrar.
        public int ExpirationHours { get; set; } = 8;
    }
}
