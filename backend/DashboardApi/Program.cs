using System.Threading.RateLimiting;
using DashboardApi.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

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
builder.Services.AddScoped<IPasswordHasher<DashboardApi.Models.User>, PasswordHasher<DashboardApi.Models.User>>();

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
app.UseRateLimiter();

app.MapControllers();
app.Run();
