using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using DashboardApi.Data;
using DashboardApi.DTOs;
using DashboardApi.Models;

namespace DashboardApi.Services;

// Interface
public interface IUserService
{
    Task<PagedResultDto<UserResponseDto>> GetUsersAsync(UserListRequestDto request, CancellationToken cancellationToken);
    Task<UserResponseDto?> GetUserAsync(long id, CancellationToken cancellationToken);
    Task<UserResult> CreateUserAsync(UserRequestDto request, CancellationToken cancellationToken);
    Task<UserResult> UpdateUserAsync(long id, UserRequestDto request, CancellationToken cancellationToken);
    Task<UserResult> UpdateStatusAsync(long id, bool isActive, CancellationToken cancellationToken);
    // null = el usuario no existe.
    Task<PagedResultDto<UserAccessResponseDto>?> GetAccessHistoryAsync(long id, PageRequestDto request, CancellationToken cancellationToken);
}

// Resultado de una escritura. El servicio no conoce HTTP: UsersController lo traduce
// (Ok → 200/201, NotFound → 404, CompanyNotFound/RoleNotFound → 400, EmailInUse → 409).
public enum UserResultStatus
{
    Ok,
    NotFound,
    CompanyNotFound,
    RoleNotFound,
    EmailInUse
}

// InvitationSent solo aplica al alta: false = el usuario quedó creado pero el correo falló.
public record UserResult(UserResultStatus Status, UserResponseDto? User = null, bool InvitationSent = false);

// Implementation
public class UserService : IUserService
{
    private readonly AppDbContext _context;
    private readonly IInvitationService _invitationService;

    public UserService(AppDbContext context, IInvitationService invitationService)
    {
        _context = context;
        _invitationService = invitationService;
    }

    // Proyección única para listado y detalle: nunca expone PasswordHash.
    private static readonly Expression<Func<User, UserResponseDto>> ToResponse = u => new UserResponseDto
    {
        Id = u.Id,
        FirstName = u.FirstName,
        LastName = u.LastName,
        Email = u.Email,
        CompanyId = u.CompanyId,
        CompanyName = u.Company.Name,
        RoleId = u.RoleId,
        RoleName = u.Role.Name,
        IsActive = u.IsActive,
        HasPassword = u.PasswordHash != null,
        LastAccessAt = u.LastAccessAt,
        CreatedAt = u.CreatedAt,
        UpdatedAt = u.UpdatedAt,
        CreatedBy = u.CreatedBy
    };

    public async Task<PagedResultDto<UserResponseDto>> GetUsersAsync(UserListRequestDto request, CancellationToken cancellationToken)
    {
        var query = _context.Users.AsNoTracking();

        if (request.CompanyId.HasValue)
        {
            var companyId = request.CompanyId.Value;
            query = query.Where(u => u.CompanyId == companyId);
        }

        if (request.RoleId.HasValue)
        {
            var roleId = request.RoleId.Value;
            query = query.Where(u => u.RoleId == roleId);
        }

        if (request.IsActive.HasValue)
        {
            var isActive = request.IsActive.Value;
            query = query.Where(u => u.IsActive == isActive);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            // Con la collation de la BD (Modern_Spanish_CI_AS) no distingue mayúsculas, sí tildes.
            var search = request.Search.Trim();
            query = query.Where(u => (u.FirstName + " " + u.LastName).Contains(search) || u.Email.Contains(search));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        // Más recientes primero: al crear un usuario y refrescar, aparece arriba en la página 1.
        var items = await query
            .OrderByDescending(u => u.CreatedAt)
            .ThenByDescending(u => u.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(ToResponse)
            .ToListAsync(cancellationToken);

        return new PagedResultDto<UserResponseDto>
        {
            Items = items,
            TotalCount = totalCount,
            Page = request.Page,
            PageSize = request.PageSize
        };
    }

    public async Task<UserResponseDto?> GetUserAsync(long id, CancellationToken cancellationToken)
    {
        return await _context.Users
            .AsNoTracking()
            .Where(u => u.Id == id)
            .Select(ToResponse)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<UserResult> CreateUserAsync(UserRequestDto request, CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(request.Email);
        var companyId = request.CompanyId!.Value;
        var roleId = request.RoleId!.Value;

        var error = await ValidateAsync(0, email, companyId, roleId, cancellationToken);
        if (error.HasValue)
            return new UserResult(error.Value);

        var user = new User
        {
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Email = email,
            CompanyId = companyId,
            RoleId = roleId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            // TODO(auth): guardar quién lo creó (el correo del usuario autenticado).
            CreatedBy = null
        };

        _context.Users.Add(user);
        await _context.SaveChangesAsync(cancellationToken);

        // El usuario ya quedó guardado: si el correo falla NO se borra; se informa al front para
        // que se pueda reenviar la invitación. PasswordHash queda en null hasta que la use.
        var invitation = await _invitationService.CreateAndSendAsync(user.Id, cancellationToken);

        return new UserResult(
            UserResultStatus.Ok,
            await GetUserAsync(user.Id, cancellationToken),
            InvitationSent: invitation == InvitationResult.Sent);
    }

    public async Task<UserResult> UpdateUserAsync(long id, UserRequestDto request, CancellationToken cancellationToken)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
            return new UserResult(UserResultStatus.NotFound);

        var email = NormalizeEmail(request.Email);
        var companyId = request.CompanyId!.Value;
        var roleId = request.RoleId!.Value;

        var error = await ValidateAsync(id, email, companyId, roleId, cancellationToken);
        if (error.HasValue)
            return new UserResult(error.Value);

        user.FirstName = request.FirstName.Trim();
        user.LastName = request.LastName.Trim();
        user.Email = email;
        user.CompanyId = companyId;
        user.RoleId = roleId;
        user.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        return new UserResult(UserResultStatus.Ok, await GetUserAsync(id, cancellationToken));
    }

    public async Task<UserResult> UpdateStatusAsync(long id, bool isActive, CancellationToken cancellationToken)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
            return new UserResult(UserResultStatus.NotFound);

        if (user.IsActive != isActive)
        {
            user.IsActive = isActive;
            user.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);
        }

        return new UserResult(UserResultStatus.Ok, await GetUserAsync(id, cancellationToken));
    }

    public async Task<PagedResultDto<UserAccessResponseDto>?> GetAccessHistoryAsync(
        long id, PageRequestDto request, CancellationToken cancellationToken)
    {
        if (!await _context.Users.AnyAsync(u => u.Id == id, cancellationToken))
            return null;

        var query = _context.UserAccessLogs.AsNoTracking().Where(a => a.UserId == id);

        var totalCount = await query.CountAsync(cancellationToken);

        // Más recientes primero.
        var items = await query
            .OrderByDescending(a => a.AccessedAt)
            .ThenByDescending(a => a.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(a => new UserAccessResponseDto
            {
                Id = a.Id,
                AccessedAt = a.AccessedAt,
                IpAddress = a.IpAddress,
                UserAgent = a.UserAgent
            })
            .ToListAsync(cancellationToken);

        return new PagedResultDto<UserAccessResponseDto>
        {
            Items = items,
            TotalCount = totalCount,
            Page = request.Page,
            PageSize = request.PageSize
        };
    }

    // Reglas de negocio compartidas por alta y edición. excludeUserId: el propio usuario al
    // editar (0 en el alta), para que conservar su mismo correo no cuente como duplicado.
    private async Task<UserResultStatus?> ValidateAsync(
        long excludeUserId, string email, long companyId, int roleId, CancellationToken cancellationToken)
    {
        // Companies no tiene columna de estado: basta con que exista.
        if (!await _context.Companies.AnyAsync(c => c.Id == companyId, cancellationToken))
            return UserResultStatus.CompanyNotFound;

        if (!await _context.Roles.AnyAsync(r => r.Id == roleId && r.IsActive, cancellationToken))
            return UserResultStatus.RoleNotFound;

        if (await _context.Users.AnyAsync(u => u.Email == email && u.Id != excludeUserId, cancellationToken))
            return UserResultStatus.EmailInUse;

        return null;
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
