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

        // Permisos (sin rol en el endpoint = basta con tener sesión, incluye Solo lectura):
        //   Admin        → todo, incluidos usuarios y roles.
        //   Operador     → cargar y actualizar datos (y límites); no ve ni gestiona usuarios.
        //   Solo lectura → solo consulta.
        public const string GestionDatos = Admin + "," + Operador;
    }
}
