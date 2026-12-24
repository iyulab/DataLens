using DataLens.Adapters;
using DataLens.Models;
using UInsight;

namespace DataLens.Analyzers;

public class RegressionAnalyzer : IAnalyzer<RegressionReport>
{
    public Task<RegressionReport> AnalyzeAsync(
        DataAdapter adapter,
        AnalysisOptions options,
        ICollection<AnalysisWarning>? warnings = null)
    {
        var targetCol = options.TargetColumn;
        var numericCols = adapter.NumericColumns;

        if (string.IsNullOrEmpty(targetCol) || !numericCols.Contains(targetCol))
        {
            // 타겟 미지정 시 첫 번째 숫자 컬럼을 타겟으로 사용
            if (numericCols.Count < 2)
                return Task.FromResult(new RegressionReport { TargetColumn = targetCol });

            targetCol = numericCols[0];
        }

        var featureCols = numericCols.Where(c => c != targetCol).ToList();
        if (featureCols.Count == 0)
            return Task.FromResult(new RegressionReport { TargetColumn = targetCol });

        using var client = new InsightClient();
        var entries = new List<RegressionEntry>();

        foreach (var feature in featureCols)
        {
            try
            {
                // 두 열이 모두 있는 행만 쓴다
                var (x, y) = AlignArrays(adapter, feature, targetCol);
                if (x.Length < 3) continue;

                var result = client.Regression(x, y);
                entries.Add(new RegressionEntry
                {
                    FeatureColumn = feature,
                    Slope = result.Slope,
                    Intercept = result.Intercept,
                    RSquared = result.RSquared,
                    AdjRSquared = result.AdjRSquared,
                    FPValue = result.FPValue
                });
            }
            catch (Exception ex)
            {
                warnings?.Add(AnalysisWarning.FromException("Regression", ex, [feature, targetCol]));
            }
        }

        return Task.FromResult(new RegressionReport
        {
            TargetColumn = targetCol,
            Entries = entries
        });
    }

    private static (double[] x, double[] y) AlignArrays(DataAdapter adapter, string xCol, string yCol)
    {
        var xs = adapter.ToArray(xCol);
        var ys = adapter.ToArray(yCol);
        var xList = new List<double>();
        var yList = new List<double>();

        for (int i = 0; i < xs.Length; i++)
        {
            if (double.IsNaN(xs[i]) || double.IsNaN(ys[i])) continue;
            xList.Add(xs[i]);
            yList.Add(ys[i]);
        }

        return (xList.ToArray(), yList.ToArray());
    }
}
