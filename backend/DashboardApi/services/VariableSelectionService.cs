using DashboardApi.DTOs;

namespace DashboardApi.Services;

// Interface
public interface IVariableSelectionService
{
    Task<VariableSelectionResponseDto> GetVariableSelectionAsync(BiocideControlRequestDto request, CancellationToken cancellationToken);
}

// Implementation
//
// Replica tabla_controlo_vs_nocontrolo (variables_min_max.py, ETAPA 6) para las variables del
// boxplot: promedio de cada grupo, diferencia y p de Mann-Whitney. Parte de las mismas ventanas y
// los mismos valores que grafica BiocideControlService, para que la tabla y las cajas coincidan.
public class VariableSelectionService : IVariableSelectionService
{
    private const double SignificanceLevel = 0.05;
    private const int MinGroupSize = 3;

    // AGUA_MAX_VALIDO del análisis original: un BSW mayor es error de captura (hay un 2214 % en
    // TQ55000) y uno solo basta para falsear el promedio del grupo.
    private const string BswKey = "BSW_percent";
    private const decimal MaxValidBswPercent = 20m;

    private readonly IBiocideControlService _biocideControlService;

    public VariableSelectionService(IBiocideControlService biocideControlService)
    {
        _biocideControlService = biocideControlService;
    }

    public async Task<VariableSelectionResponseDto> GetVariableSelectionAsync(BiocideControlRequestDto request, CancellationToken cancellationToken)
    {
        var control = await _biocideControlService.GetBiocideControlAsync(request, cancellationToken);
        var controlled = control.Data.Where(w => w.Controlled == true).ToList();
        var notControlled = control.Data.Where(w => w.Controlled == false).ToList();

        return new VariableSelectionResponseDto
        {
            ControlledWindows = controlled.Count,
            NotControlledWindows = notControlled.Count,
            SignificanceLevel = SignificanceLevel,
            MinGroupSize = MinGroupSize,
            Variables = BiocideControlService.BoxplotVariables
                .Select(v => Compare(
                    v.Key,
                    v.Label,
                    ValuesOf(controlled, v.Key, v.Selector),
                    ValuesOf(notControlled, v.Key, v.Selector)))
                .OrderBy(v => v.PValue ?? double.MaxValue)
                .ToList()
        };
    }

    private static List<decimal> ValuesOf(List<BiocideControlWindowDto> group, string key, Func<BiocideControlWindowDto, decimal?> selector)
    {
        var values = BiocideControlService.ValidValues(group, selector);
        return key == BswKey ? values.Where(v => v <= MaxValidBswPercent).ToList() : values;
    }

    private static VariableSignificanceDto Compare(string key, string label, List<decimal> controlled, List<decimal> notControlled)
    {
        decimal? controlledMean = controlled.Count > 0 ? controlled.Average() : null;
        decimal? notControlledMean = notControlled.Count > 0 ? notControlled.Average() : null;
        var test = controlled.Count >= MinGroupSize && notControlled.Count >= MinGroupSize
            ? MannWhitneyTest.TwoSided(controlled, notControlled)
            : null;

        return new VariableSignificanceDto
        {
            Variable = key,
            Label = label,
            ControlledCount = controlled.Count,
            NotControlledCount = notControlled.Count,
            ControlledMean = controlledMean,
            NotControlledMean = notControlledMean,
            Difference = controlledMean - notControlledMean,
            UStatistic = test?.UStatistic,
            PValue = test?.PValue,
            Significant = test.HasValue ? test.Value.PValue < SignificanceLevel : null
        };
    }
}
