using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using DashboardApi.Data;
using DashboardApi.DTOs;
using DashboardApi.Models;

namespace DashboardApi.Services;

// Interface
public interface ILimitsService
{
    Task<List<LimitResponseDto>> GetLimitsAsync(CancellationToken cancellationToken);
    Task<LimitResult> CreateLimitAsync(LimitRequestDto request, CancellationToken cancellationToken);
    Task<LimitResult> UpdateLimitAsync(long id, LimitRequestDto request, CancellationToken cancellationToken);
}

// Resultado de una escritura. El servicio no conoce HTTP: LimitsController lo traduce
// (Ok → 200/201, NotFound → 404, VariableInUse → 409).
public enum LimitResultStatus
{
    Ok,
    NotFound,
    VariableInUse
}

public record LimitResult(LimitResultStatus Status, LimitResponseDto? Limit = null);

// Implementation
public class LimitsService : ILimitsService
{
    private readonly AppDbContext _context;

    public LimitsService(AppDbContext context)
    {
        _context = context;
    }

    private static readonly Expression<Func<Limits_Value, LimitResponseDto>> ToResponse = l => new LimitResponseDto
    {
        Id = l.Id,
        VariableKey = l.VariableKey,
        VariableName = l.VariableName,
        MinValue = l.MinValue,
        MaxValue = l.MaxValue,
        DateRegistered = l.DateRegistered
    };

    public async Task<List<LimitResponseDto>> GetLimitsAsync(CancellationToken cancellationToken)
    {
        return await _context.Limits_Values
            .AsNoTracking()
            .OrderBy(l => l.Id)
            .Select(ToResponse)
            .ToListAsync(cancellationToken);
    }

    public async Task<LimitResult> CreateLimitAsync(LimitRequestDto request, CancellationToken cancellationToken)
    {
        var name = request.VariableName.Trim();
        if (await IsNameInUseAsync(0, name, cancellationToken))
            return new LimitResult(LimitResultStatus.VariableInUse);

        var limit = new Limits_Value
        {
            VariableName = name,
            MinValue = request.MinValue,
            MaxValue = request.MaxValue,
            DateRegistered = DateTime.UtcNow
        };

        _context.Limits_Values.Add(limit);
        await _context.SaveChangesAsync(cancellationToken);

        return new LimitResult(LimitResultStatus.Ok, await GetLimitAsync(limit.Id, cancellationToken));
    }

    // VariableKey no se edita: renombrar la variable no la desconecta de su gráfica.
    public async Task<LimitResult> UpdateLimitAsync(long id, LimitRequestDto request, CancellationToken cancellationToken)
    {
        var limit = await _context.Limits_Values.FirstOrDefaultAsync(l => l.Id == id, cancellationToken);
        if (limit is null)
            return new LimitResult(LimitResultStatus.NotFound);

        var name = request.VariableName.Trim();
        if (await IsNameInUseAsync(id, name, cancellationToken))
            return new LimitResult(LimitResultStatus.VariableInUse);

        limit.VariableName = name;
        limit.MinValue = request.MinValue;
        limit.MaxValue = request.MaxValue;
        limit.DateRegistered = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        return new LimitResult(LimitResultStatus.Ok, await GetLimitAsync(id, cancellationToken));
    }

    private async Task<LimitResponseDto> GetLimitAsync(long id, CancellationToken cancellationToken)
    {
        return await _context.Limits_Values
            .AsNoTracking()
            .Where(l => l.Id == id)
            .Select(ToResponse)
            .FirstAsync(cancellationToken);
    }

    // excludeId: el propio límite al editar (0 en el alta), para que conservar su nombre no cuente
    // como duplicado. Con la collation de la BD no distingue mayúsculas.
    private async Task<bool> IsNameInUseAsync(long excludeId, string name, CancellationToken cancellationToken)
    {
        return await _context.Limits_Values
            .AnyAsync(l => l.VariableName == name && l.Id != excludeId, cancellationToken);
    }
}
