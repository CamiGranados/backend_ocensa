namespace DashboardApi.Models
{
    // Nombres de los roles sembrados en la tabla Roles (ver HasData en AppDbContext).
    // Usar siempre estas constantes en vez de strings sueltos, p.ej.
    // [Authorize(Roles = RoleNames.Admin)].
    public static class RoleNames
    {
        public const string Admin = "Admin";
        public const string Operador = "Operador";
        public const string SoloLectura = "Solo lectura";
    }
}
