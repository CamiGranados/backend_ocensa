namespace DashboardApi.Services;

// Años y meses que pidió el usuario en los filtros (null o vacío = todos).
public readonly record struct PeriodFilter(int[]? Years, int[]? Months)
{
    // ¿Entre los meses de `from` y `to` hay alguno que el filtro dejó fuera? En ese caso puede
    // haber inyecciones o muestras que no se consultaron, así que los dos registros no se pueden
    // tratar como consecutivos. Sin filtros nunca hay hueco.
    public bool SkipsMonthBetween(DateTime from, DateTime to)
    {
        var end = new DateTime(to.Year, to.Month, 1);
        for (var month = new DateTime(from.Year, from.Month, 1).AddMonths(1); month < end; month = month.AddMonths(1))
        {
            if (!Includes(month)) return true;
        }

        return false;
    }

    private bool Includes(DateTime month) =>
        (Years is not { Length: > 0 } || Years.Contains(month.Year))
        && (Months is not { Length: > 0 } || Months.Contains(month.Month));
}
