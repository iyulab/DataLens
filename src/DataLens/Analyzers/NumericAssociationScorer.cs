using DataLens.Adapters;
using DataLens.Models;

namespace DataLens.Analyzers;

/// <summary>숫자 타깃과 숫자 피처 하나하나의 Spearman 순위 상관. 열마다 둘 다 있는 행만 쓴다.</summary>
internal static class NumericAssociationScorer
{
    /// <summary>이보다 적은 행으로는 순위 상관을 말하지 않는다(0).</summary>
    private const int MinRows = 3;

    public static UnivariateSummary Rank(DataAdapter adapter, string target)
    {
        var y = adapter.ToArray(target);
        var features = adapter.NumericColumns.Where(column => column != target)
            .Select((column, index) => Score(column, index, adapter.ToArray(column), y))
            .OrderByDescending(feature => Math.Abs(feature.Rho))
            .ToList();
        return new UnivariateSummary { Features = features };
    }

    private static UnivariateFeatureResult Score(string name, int index, double[] x, double[] y)
    {
        var rows = Enumerable.Range(0, x.Length).Where(i => !double.IsNaN(x[i]) && !double.IsNaN(y[i])).ToArray();
        var rho = rows.Length < MinRows
            ? 0
            : Correlation(Ranks([.. rows.Select(i => x[i])]), Ranks([.. rows.Select(i => y[i])]));
        return new UnivariateFeatureResult { Name = name, Index = index, Rho = rho, Rows = rows.Length };
    }

    /// <summary>1 부터의 순위. 같은 값은 그 자리들의 평균 순위를 나눠 갖는다.</summary>
    private static double[] Ranks(double[] values)
    {
        var order = Enumerable.Range(0, values.Length).ToArray();
        Array.Sort((double[])values.Clone(), order);
        var ranks = new double[values.Length];
        for (var start = 0; start < order.Length;)
        {
            var end = start;
            while (end + 1 < order.Length && values[order[end + 1]] == values[order[start]])
                end++;
            for (var i = start; i <= end; i++)
                ranks[order[i]] = (start + end) / 2.0 + 1;
            start = end + 1;
        }

        return ranks;
    }

    private static double Correlation(double[] a, double[] b)
    {
        var mean = (a.Length + 1) / 2.0; // 순위의 평균은 동률이 있어도 같다
        double ab = 0, aa = 0, bb = 0;
        for (var i = 0; i < a.Length; i++)
        {
            ab += (a[i] - mean) * (b[i] - mean);
            aa += (a[i] - mean) * (a[i] - mean);
            bb += (b[i] - mean) * (b[i] - mean);
        }

        return aa == 0 || bb == 0 ? 0 : ab / Math.Sqrt(aa * bb);
    }
}
