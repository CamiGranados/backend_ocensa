using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using DashboardApi.Models;

namespace DashboardApi.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<Measurement> Measurements { get; set; }
        public DbSet<TankDailyOperation> TankDailyOperations { get; set; }
        public DbSet<Company> Companies { get; set; }
        public DbSet<Tank> Tanks { get; set; }
        public DbSet<Upload> Uploads { get; set; }
        public DbSet<PhysicalChemistry> PhysicalChemistries { get; set; }
        public DbSet<TargetScenario> TargetScenarios { get; set; }
        public DbSet<TankTargetPeriod> TankTargetPeriods { get; set; }
        public DbSet<Limits_Value> Limits_Values { get; set; }
        public DbSet<Role> Roles { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<UserInvitation> UserInvitations { get; set; }
        public DbSet<PasswordResetToken> PasswordResetTokens { get; set; }
        public DbSet<UserAccessLog> UserAccessLogs { get; set; }
        public DbSet<DataChangeRequest> DataChangeRequests { get; set; }
        public DbSet<Notification> Notifications { get; set; }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            // Precision for every decimal property, instead of repeating HasPrecision per field
            configurationBuilder.Properties<decimal>().HavePrecision(18, 4);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // Una operación diaria por empresa + tanque + fecha. Es la clave natural de la carga
            // y lo que hace rápida la consulta de cada vista (filtra por tanque + rango de fechas).
            modelBuilder.Entity<TankDailyOperation>()
                .HasIndex(o => new { o.CompanyId, o.TankId, o.Date })
                .IsUnique();

            // Borrar una empresa/tanque no arrastra sus operaciones (evita rutas de cascada múltiples).
            modelBuilder.Entity<TankDailyOperation>()
                .HasOne(o => o.Company)
                .WithMany()
                .HasForeignKey(o => o.CompanyId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<TankDailyOperation>()
                .HasOne(o => o.Tank)
                .WithMany()
                .HasForeignKey(o => o.TankId)
                .OnDelete(DeleteBehavior.Restrict);

            // Un valor microbiológico por operación + punto de muestreo.
            modelBuilder.Entity<Measurement>()
                .HasIndex(m => new { m.OperationId, m.Sampling_Point })
                .IsUnique();

            modelBuilder.Entity<Measurement>()
                .HasOne(m => m.Operation)
                .WithMany(o => o.Measurements)
                .HasForeignKey(m => m.OperationId)
                .OnDelete(DeleteBehavior.Cascade);

            // Escenarios de meta: "Contractual", "Línea base", "Actual" (nombre único).
            modelBuilder.Entity<TargetScenario>()
                .HasIndex(s => s.Name)
                .IsUnique();

            // Un solo periodo por empresa + tanque + escenario + fecha de inicio.
            // Es la clave natural que usa la carga para no duplicar en re-cargas.
            modelBuilder.Entity<TankTargetPeriod>()
                .HasIndex(t => new { t.CompanyId, t.TankId, t.ScenarioId, t.ValidFrom })
                .IsUnique();

            modelBuilder.Entity<Tank>()
                .Property(t => t.FluidType)
                .HasMaxLength(200);

            // Relaciones explícitas con Restrict: borrar una empresa/tanque/escenario
            // no debe arrastrar sus metas (además evita rutas de cascada múltiples en SQL Server).
            modelBuilder.Entity<TankTargetPeriod>()
                .HasOne(t => t.Company)
                .WithMany(c => c.TankTargetPeriods)
                .HasForeignKey(t => t.CompanyId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<TankTargetPeriod>()
                .HasOne(t => t.Tank)
                .WithMany(t => t.TankTargetPeriods)
                .HasForeignKey(t => t.TankId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<TankTargetPeriod>()
                .HasOne(t => t.Scenario)
                .WithMany(s => s.TankTargetPeriods)
                .HasForeignKey(t => t.ScenarioId)
                .OnDelete(DeleteBehavior.Restrict);

            // ----- Usuarios y roles -----

            modelBuilder.Entity<Role>()
                .HasIndex(r => r.Name)
                .IsUnique();

            // Default en BD = true. El sentinel en true hace que EF sí envíe un false explícito
            // (con el sentinel por defecto, false, lo omitiría y la BD pondría true).
            modelBuilder.Entity<Role>()
                .Property(r => r.IsActive)
                .HasDefaultValue(true)
                .HasSentinel(true);

            modelBuilder.Entity<Role>().HasData(
                new Role { Id = 1, Name = RoleNames.Admin, IsActive = true },
                new Role { Id = 2, Name = RoleNames.Operador, IsActive = true },
                new Role { Id = 3, Name = RoleNames.SoloLectura, IsActive = true });

            modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique();

            modelBuilder.Entity<User>()
                .HasIndex(u => u.CompanyId);

            modelBuilder.Entity<User>()
                .HasIndex(u => u.RoleId);

            modelBuilder.Entity<User>()
                .Property(u => u.IsActive)
                .HasDefaultValue(true)
                .HasSentinel(true);

            // SQL Server no guarda el "Kind" del DateTime: se marca como UTC al leer para que el
            // JSON salga con "Z" y el front lo convierta bien a hora local.
            var utc = new ValueConverter<DateTime, DateTime>(
                v => v,
                v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            modelBuilder.Entity<User>().Property(u => u.CreatedAt).HasConversion(utc);
            modelBuilder.Entity<User>().Property(u => u.UpdatedAt).HasConversion(utc);
            modelBuilder.Entity<User>().Property(u => u.LastAccessAt).HasConversion(utc);

            // Restrict: borrar una empresa o un rol no arrastra a sus usuarios.
            // Company no lleva navegación inversa (su JSON se expone tal cual en listCompanies).
            modelBuilder.Entity<User>()
                .HasOne(u => u.Company)
                .WithMany()
                .HasForeignKey(u => u.CompanyId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<User>()
                .HasOne(u => u.Role)
                .WithMany()
                .HasForeignKey(u => u.RoleId)
                .OnDelete(DeleteBehavior.Restrict);

            // ----- Invitaciones -----

            // Se busca por el hash del token: único e indexado.
            modelBuilder.Entity<UserInvitation>()
                .HasIndex(i => i.TokenHash)
                .IsUnique();

            modelBuilder.Entity<UserInvitation>()
                .HasIndex(i => i.UserId);

            modelBuilder.Entity<UserInvitation>().Property(i => i.ExpiresAt).HasConversion(utc);
            modelBuilder.Entity<UserInvitation>().Property(i => i.UsedAt).HasConversion(utc);
            modelBuilder.Entity<UserInvitation>().Property(i => i.CreatedAt).HasConversion(utc);

            // Restrict: no se borran usuarios (se desactivan), y si algún día se borra uno, que no
            // arrastre en silencio su historial de invitaciones.
            modelBuilder.Entity<UserInvitation>()
                .HasOne(i => i.User)
                .WithMany()
                .HasForeignKey(i => i.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // ----- Recuperación de contraseña -----

            // Se busca por el hash del token: único e indexado.
            modelBuilder.Entity<PasswordResetToken>()
                .HasIndex(t => t.TokenHash)
                .IsUnique();

            // Para la espera entre dos correos al mismo usuario (último CreatedAt por usuario).
            modelBuilder.Entity<PasswordResetToken>()
                .HasIndex(t => new { t.UserId, t.CreatedAt });

            modelBuilder.Entity<PasswordResetToken>().Property(t => t.ExpiresAt).HasConversion(utc);
            modelBuilder.Entity<PasswordResetToken>().Property(t => t.UsedAt).HasConversion(utc);
            modelBuilder.Entity<PasswordResetToken>().Property(t => t.CreatedAt).HasConversion(utc);

            // Restrict, por lo mismo que las invitaciones.
            modelBuilder.Entity<PasswordResetToken>()
                .HasOne(t => t.User)
                .WithMany()
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // ----- Historial de accesos -----

            // El historial se pide por usuario, del más reciente al más antiguo.
            modelBuilder.Entity<UserAccessLog>()
                .HasIndex(a => new { a.UserId, a.AccessedAt });

            modelBuilder.Entity<UserAccessLog>().Property(a => a.AccessedAt).HasConversion(utc);

            modelBuilder.Entity<UserAccessLog>()
                .HasOne(a => a.User)
                .WithMany()
                .HasForeignKey(a => a.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // ----- Solicitudes de actualización de datos (aprobación de un Admin) -----

            modelBuilder.Entity<DataChangeRequest>()
                .HasIndex(r => r.Status);

            modelBuilder.Entity<DataChangeRequest>().Property(r => r.RequestedAt).HasConversion(utc);
            modelBuilder.Entity<DataChangeRequest>().Property(r => r.ReviewedAt).HasConversion(utc);

            // Dos relaciones con Users: Restrict en las dos (no se borran usuarios, y SQL Server no
            // admite dos rutas de cascada hacia la misma tabla).
            modelBuilder.Entity<DataChangeRequest>()
                .HasOne(r => r.RequestedBy)
                .WithMany()
                .HasForeignKey(r => r.RequestedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<DataChangeRequest>()
                .HasOne(r => r.ReviewedBy)
                .WithMany()
                .HasForeignKey(r => r.ReviewedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // ----- Notificaciones -----

            // La campana pide las del usuario, de la más reciente a la más antigua.
            modelBuilder.Entity<Notification>()
                .HasIndex(n => new { n.UserId, n.CreatedAt });

            modelBuilder.Entity<Notification>().Property(n => n.CreatedAt).HasConversion(utc);
            modelBuilder.Entity<Notification>().Property(n => n.ReadAt).HasConversion(utc);

            modelBuilder.Entity<Notification>()
                .HasOne(n => n.User)
                .WithMany()
                .HasForeignKey(n => n.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Notification>()
                .HasOne(n => n.DataChangeRequest)
                .WithMany()
                .HasForeignKey(n => n.DataChangeRequestId)
                .OnDelete(DeleteBehavior.Restrict);

            // ----- Límites operacionales -----

            modelBuilder.Entity<Limits_Value>()
                .HasIndex(l => l.VariableName)
                .IsUnique();

            // Único solo entre las que tienen clave (EF filtra los null del índice).
            modelBuilder.Entity<Limits_Value>()
                .HasIndex(l => l.VariableKey)
                .IsUnique();

            modelBuilder.Entity<Limits_Value>().Property(l => l.DateRegistered).HasConversion(utc);

            // Variables de la vista Fisicoquímica, con los límites que el front traía fijos. Son
            // los valores iniciales: después se editan desde la app y la migración no los pisa.
            var limitsDate = new DateTime(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);
            modelBuilder.Entity<Limits_Value>().HasData(
                new Limits_Value { Id = 1, VariableKey = "temperatureC", VariableName = "Temperatura", MinValue = -35m, MaxValue = 35m, DateRegistered = limitsDate },
                new Limits_Value { Id = 2, VariableKey = "h2S", VariableName = "H2S", MinValue = 0m, MaxValue = 0.5m, DateRegistered = limitsDate },
                new Limits_Value { Id = 3, VariableKey = "ph", VariableName = "pH", MinValue = 5m, MaxValue = 7.5m, DateRegistered = limitsDate },
                new Limits_Value { Id = 4, VariableKey = "conductivity", VariableName = "Conductividad", MinValue = 0m, MaxValue = 5000m, DateRegistered = limitsDate },
                new Limits_Value { Id = 5, VariableKey = "alkalinity", VariableName = "Alcalinidad", MinValue = 0m, MaxValue = 500m, DateRegistered = limitsDate },
                new Limits_Value { Id = 6, VariableKey = "calcium", VariableName = "Calcio", MinValue = 0m, MaxValue = 150m, DateRegistered = limitsDate });
        }
    }
}
