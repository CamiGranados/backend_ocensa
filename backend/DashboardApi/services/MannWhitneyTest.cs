namespace DashboardApi.Services;

public readonly record struct MannWhitneyResult(double UStatistic, double PValue);

// U de Mann-Whitney bilateral para dos muestras independientes. Compara rangos (el orden de los
// valores), no promedios: no asume distribución normal ni varianzas iguales.
// Mismo resultado que scipy.stats.mannwhitneyu(a, b, alternative="two-sided"), que es lo que usa
// variables_min_max.py: p exacto si algún grupo tiene 8 datos o menos y no hay valores repetidos;
// si no, aproximación normal con corrección por empates y por continuidad.
public static class MannWhitneyTest
{
    private const int ExactMaxGroupSize = 8;

    // UStatistic es el U del primer grupo. Null si algún grupo está vacío o si todos los valores
    // son iguales (no hay nada que ordenar).
    public static MannWhitneyResult? TwoSided(IReadOnlyCollection<decimal> first, IReadOnlyCollection<decimal> second)
    {
        int n1 = first.Count, n2 = second.Count;
        if (n1 == 0 || n2 == 0) return null;

        var sorted = first.Select(v => (Value: v, IsFirst: true))
            .Concat(second.Select(v => (Value: v, IsFirst: false)))
            .OrderBy(x => x.Value)
            .ToList();

        double n = n1 + n2;
        double firstRankSum = 0, tieTerm = 0;
        for (var start = 0; start < sorted.Count;)
        {
            var end = start;
            while (end < sorted.Count && sorted[end].Value == sorted[start].Value) end++;

            // Los empatados comparten el promedio de los rangos (base 1) que ocupan.
            var averageRank = (start + 1 + end) / 2.0;
            for (var i = start; i < end; i++)
            {
                if (sorted[i].IsFirst) firstRankSum += averageRank;
            }

            double ties = end - start;
            tieTerm += ties * ties * ties - ties;
            start = end;
        }

        if (sorted[0].Value == sorted[^1].Value) return null;

        var u1 = firstRankSum - n1 * (n1 + 1) / 2.0;
        var uMax = Math.Max(u1, (double)n1 * n2 - u1);

        double pValue;
        if (Math.Min(n1, n2) <= ExactMaxGroupSize && tieTerm == 0)
        {
            pValue = 2 * ExactUpperTail((int)Math.Round(uMax), n1, n2);
        }
        else
        {
            var mean = n1 * (double)n2 / 2;
            var deviation = Math.Sqrt(n1 * (double)n2 / 12 * (n + 1 - tieTerm / (n * (n - 1))));
            var z = (uMax - mean - 0.5) / deviation;
            pValue = Erfc(z / Math.Sqrt(2)); // = 2 * P(Z >= z)
        }

        return new MannWhitneyResult(u1, Math.Clamp(pValue, 0, 1));
    }

    // P(U >= u) cuando los dos grupos vienen de la misma población. La cantidad de formas de
    // obtener cada U son los coeficientes de  prod_{i=1..k} (1 - x^(m+i)) / (1 - x^i).
    private static double ExactUpperTail(int u, int n1, int n2)
    {
        int k = Math.Min(n1, n2), m = Math.Max(n1, n2);
        var ways = new double[k * m + 1];
        ways[0] = 1;
        for (var i = 1; i <= k; i++)
        {
            for (var j = ways.Length - 1; j >= m + i; j--) ways[j] -= ways[j - m - i];
            for (var j = i; j < ways.Length; j++) ways[j] += ways[j - i];
        }

        return ways.Skip(u).Sum() / ways.Sum();
    }

    // Función error complementaria (Numerical Recipes, erfcc): error relativo < 1.2e-7.
    private static double Erfc(double x)
    {
        var z = Math.Abs(x);
        var t = 1 / (1 + 0.5 * z);
        var value = t * Math.Exp(-z * z - 1.26551223 + t * (1.00002368 + t * (0.37409196 + t * (0.09678418
            + t * (-0.18628806 + t * (0.27886807 + t * (-1.13520398 + t * (1.48851587
            + t * (-0.82215223 + t * 0.17087277)))))))));
        return x >= 0 ? value : 2 - value;
    }
}
