using DataLens;
using DataLens.Analyzers;
using DataLens.Models;

namespace DataLens.Sample.Examples;

/// <summary>
/// README "Analysis Modules" 1~9 의 코드 블록 잠금. 각 메서드는 README 본문과 1:1 대응.
/// </summary>
internal static class ModuleExamples
{
    internal static async Task ProfilingAsync(string filePath)
    {
        var profile = await DataLensEngine.Profile(filePath);
        Console.WriteLine($"Rows: {profile.RowCount}, Columns: {profile.ColumnCount}");
        foreach (var col in profile.Columns)
        {
            Console.WriteLine($"{col.Name}: type={col.DataType}, null={col.NullPercentage:F1}%");
        }
    }

    internal static async Task DescriptiveAsync(string filePath)
    {
        var analysis = await DataLensEngine.Analyze(filePath);
        foreach (var col in analysis.Descriptive!.Columns)
        {
            Console.WriteLine($"{col.Name}: mean={col.Mean:F3}, std={col.Std:F3}, skew={col.Skewness:F3}");
        }
    }

    internal static async Task CorrelationAsync(string filePath)
    {
        var analysis = await DataLensEngine.Analyze(filePath);
        var corr = analysis.Correlation!;
        foreach (var pair in corr.HighCorrelationPairs)
        {
            Console.WriteLine($"{pair.Column1} ~ {pair.Column2}: r={pair.Value:F3}");
        }
    }

    internal static async Task RegressionAsync(string filePath)
    {
        var options = new AnalysisOptions { TargetColumn = "S_OutputPower", IncludeRegression = true };
        var analysis = await DataLensEngine.Analyze(filePath, options);
        var regression = analysis.Regression!;
        foreach (var entry in regression.Entries)
        {
            Console.WriteLine($"{entry.FeatureColumn}: slope={entry.Slope:F4}, R²={entry.RSquared:F4}");
        }
    }

    internal static async Task ClusterAsync(string filePath)
    {
        var analysis = await DataLensEngine.Analyze(filePath);
        var clusters = analysis.Clusters!;
        Console.WriteLine($"Optimal K={clusters.OptimalK}");
        if (clusters.KMeans is { } km)
        {
            foreach (var cluster in km.ClusterSizes)
            {
                Console.WriteLine($"Cluster {cluster.ClusterId}: {cluster.Size} rows");
            }
        }
    }

    internal static async Task OutliersAsync(string filePath)
    {
        var analysis = await DataLensEngine.Analyze(filePath);
        var outliers = analysis.Outliers!;
        Console.WriteLine($"Outliers: {outliers.OutlierCount} rows ({outliers.OutlierPercentage:F1}%)");
        if (outliers.IsolationForest is { } iso)
        {
            Console.WriteLine($"  IsolationForest: the {iso.AnomalyCount} highest-scoring rows ({iso.Contamination:P0} by setting), score > {iso.Threshold:F3}");
        }
    }

    internal static async Task FeatureImportanceAsync(string filePath)
    {
        var report = await DataLensEngine.FeatureImportance(filePath, target: "Machining_Process");
        foreach (var feat in report.Importance!.Scores)
        {
            Console.WriteLine($"  {feat.Name}: {feat.Score:F4}");
        }
    }

    internal static async Task PcaAsync(string filePath)
    {
        var analysis = await DataLensEngine.Analyze(filePath);
        var pca = analysis.Pca!;
        Console.WriteLine($"Components: {pca.NComponents}, total variance explained: {pca.TotalExplainedVariance:P1}");
        for (int i = 0; i < pca.ExplainedVariance.Length; i++)
        {
            Console.WriteLine($"  PC{i + 1}: {pca.ExplainedVariance[i]:P1}");
        }
    }

    internal static async Task ChangepointAsync(string filePath)
    {
        var options = new AnalysisOptions
        {
            IncludeChangepoints = true,
            ChangepointCost = ChangepointCost.Normal, // mean + variance
            ChangepointMinSegmentLength = 10
        };
        var analysis = await DataLensEngine.Analyze(filePath, options);
        _ = analysis;
    }

    internal static Task TimeSeriesAsync()
    {
        double[] series = [.. Enumerable.Range(0, 84).Select(i => (double)(i % 7))];
        series[50] += 15;

        SeriesPeriod period = TimeSeriesAnalyzer.EstimatePeriod(series);
        Console.WriteLine($"period: {period.Period?.ToString() ?? "none"}");      // 7

        SeriesAnomalyReport report = TimeSeriesAnalyzer.SpectralResidual(
            series, new SpectralResidualOptions { Threshold = 3.0 });
        Console.WriteLine($"anomalies: {string.Join(", ", report.Anomalies)}");  // 50

        SeriesAutocorrelation correlogram = TimeSeriesAnalyzer.Autocorrelation(series, maxLag: 14);
        Console.WriteLine($"acf at the period: {correlogram.Acf[7]:F2}");         // 0.49, past the 0.21 band

        SeriesStationarity tests = TimeSeriesAnalyzer.Stationarity(series);
        Console.WriteLine($"ADF rejects a unit root at 5%: {tests.Adf.Levels[1].Rejected}");
        Console.WriteLine($"KPSS rejects stationarity at 5%: {tests.Kpss.Levels[2].Rejected}");
        return Task.CompletedTask;
    }
}
