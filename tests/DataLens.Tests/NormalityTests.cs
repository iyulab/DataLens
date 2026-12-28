using System.Globalization;
using DataLens.Adapters;
using DataLens.Analyzers;
using FilePrepper.Pipeline;

namespace DataLens.Tests;

/// <summary>
/// The mean and the standard deviation are fitted to the column, so a p-value for a distribution known beforehand rejects almost nothing.
/// Each test should reject about 5% of normal columns at the 5% level.
/// </summary>
public class NormalityTests
{
    private const int Columns = 200;

    [Fact]
    public async Task TheKolmogorovSmirnovTestRejectsNormalColumnsAtItsLevel()
    {
        var rng = new Random(23);
        double Normal() => Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble());
        var data = Enumerable.Range(0, 100)
            .Select(_ => Enumerable.Range(0, Columns).ToDictionary(c => $"c{c}", _ => Normal().ToString("R", CultureInfo.InvariantCulture)))
            .ToList();

        var report = await new DistributionAnalyzer().AnalyzeAsync(new DataAdapter(DataPipeline.FromData(data).ToDataFrame()), new AnalysisOptions());

        Assert.Equal(Columns, report.Columns.Count);
        Assert.InRange(report.Columns.Count(c => c.KsPValue < 0.05), 3, 20);
    }
}
