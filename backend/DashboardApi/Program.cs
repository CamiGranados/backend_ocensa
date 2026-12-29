using System.Text;
using System.Threading.RateLimiting;
using DashboardApi.Config;
using DashboardApi.Data;
using DashboardApi.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    // Botón "Authorize" de Swagger: pegar el token de POST api/auth/login.
    var bearer = new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
    };
    options.AddSecurityDefinition("Bearer", bearer);
    options.AddSecurityRequirement(new OpenApiSecurityRequirement { [bearer] = Array.Empty<string>() });
});

// Sesión con JWT (POST api/auth/login). Jwt:Key viene de user-secrets en local y de la variable
// de entorno Jwt__Key en el servidor; sin ella la API no arranca.
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection("Jwt"));
var jwt = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
if (Encoding.UTF8.GetByteCount(jwt.Key) < 32)
{
    throw new InvalidOperationException(
        "Falta Jwt:Key (mínimo 32 caracteres). En local: dotnet user-secrets set \"Jwt:Key\" \"<valor>\"; " +
        "en el servidor: variable de entorno Jwt__Key.");
}

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Claims con su nombre corto ("email", "role"), tal como los escribe LoginService.
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = LoginService.SigningKey(jwt.Key),
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = LoginService.EmailClaim,
            RoleClaimType = LoginService.RoleClaim
        };

        // Un token bien firmado no basta: si el usuario fue bloqueado o le cambiaron el rol
        // después de iniciar sesión, responde 401 y el front lo manda al login.
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var loginService = context.HttpContext.RequestServices.GetRequiredService<ILoginService>();
                if (!await loginService.IsSessionValidAsync(context.Principal!, context.HttpContext.RequestAborted))
                    context.Fail("La sesión ya no es válida: el usuario fue bloqueado o cambió su rol.");
            }
        };
    });

// Por defecto todo endpoint exige sesión (cualquier rol, incluido Solo lectura). Los que piden
// un rol llevan [Authorize(Roles = ...)] (ver RoleNames); los públicos, [AllowAnonymous].
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
});

// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("CorsPolicy", builder => builder.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader());
});


builder.Services.AddSingleton<DashboardApi.Services.ConfigService>();
builder.Services.AddScoped<DashboardApi.Services.FileReaderService>();
builder.Services.AddScoped<DashboardApi.Services.FileValidatorService>();
builder.Services.AddScoped<IAnalysisService, AnalysisService>();
builder.Services.AddScoped<DashboardApi.Services.OverviewService>();
builder.Services.AddScoped<DashboardApi.Services.IThpsReviewService, DashboardApi.Services.ThpsReviewService>();
builder.Services.AddScoped<DashboardApi.Services.IMicroService, DashboardApi.Services.MicroService>();
builder.Services.AddScoped<DashboardApi.Services.IPhysicalChemistryService, DashboardApi.Services.PhysicalChemistryService>();
builder.Services.AddScoped<DashboardApi.Services.IMonthlyInjectionsService, DashboardApi.Services.MonthlyInjectionsService>();
builder.Services.AddScoped<DashboardApi.Services.IBiocideControlService, DashboardApi.Services.BiocideControlService>();
builder.Services.AddScoped<DashboardApi.Services.IVariableSelectionService, DashboardApi.Services.VariableSelectionService>();
builder.Services.AddScoped<DashboardApi.Services.IBiocideEfficacyService, DashboardApi.Services.BiocideEfficacyService>();
builder.Services.AddScoped<DashboardApi.Services.IUserService, DashboardApi.Services.UserService>();
builder.Services.AddScoped<DashboardApi.Services.ILimitsService, DashboardApi.Services.LimitsService>();
builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlServer(
    builder.Configuration.GetConnectionString("DefaultConnection")));

// Invitaciones por correo. Email:Username/Password vienen de User Secrets o variables de entorno.
builder.Services.Configure<DashboardApi.Config.EmailOptions>(builder.Configuration.GetSection("Email"));
builder.Services.Configure<DashboardApi.Config.InvitationOptions>(builder.Configuration.GetSection("Invitations"));
builder.Services.AddSingleton<DashboardApi.Services.IEmailTemplateRenderer, DashboardApi.Services.EmailTemplateRenderer>();
// Para SendGrid / Amazon SES: registrar aquí otra implementación de IEmailSender.
builder.Services.AddScoped<DashboardApi.Services.IEmailSender, DashboardApi.Services.SmtpEmailSender>();
builder.Services.AddScoped<DashboardApi.Services.IInvitationService, DashboardApi.Services.InvitationService>();
// "¿Olvidó su contraseña?": el endpoint encola y el worker crea el enlace y envía el correo.
builder.Services.Configure<DashboardApi.Config.PasswordResetOptions>(builder.Configuration.GetSection("PasswordReset"));
builder.Services.AddScoped<DashboardApi.Services.IPasswordResetService, DashboardApi.Services.PasswordResetService>();
builder.Services.AddSingleton<DashboardApi.Services.PasswordResetQueue>();
builder.Services.AddHostedService<DashboardApi.Services.PasswordResetWorker>();
builder.Services.AddScoped<IPasswordHasher<DashboardApi.Models.User>, PasswordHasher<DashboardApi.Models.User>>();
builder.Services.AddScoped<ILoginService, LoginService>();

// Endpoints públicos de AuthController: 10 peticiones por minuto por IP.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(AuthController.RateLimitPolicy, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "sin-ip",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

var app = builder.Build();


// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors("CorsPolicy");
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();
app.Run();
