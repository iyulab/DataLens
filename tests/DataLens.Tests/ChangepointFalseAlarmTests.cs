using System.Globalization;
using DataLens.Adapters;
using DataLens.Analyzers;
using DataLens.Models;
using FilePrepper.Pipeline;

namespace DataLens.Tests;

/// <summary>
/// With its defaults the search reported changes in most series of plain noise. How often it does so is a property worth holding.
/// </summary>
public class ChangepointFalseAlarmTests
{
    private const int Columns = 100;

    private static DataAdapter Noise(int rows, int columns)
    {
        var rng = new Random(17);
        double Normal() => Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble());
        var data = Enumerable.Range(0, rows)
            .Select(_ => Enumerable.Range(0, columns).ToDictionary(c => $"c{c}", _ => Normal().ToString("R", CultureInfo.InvariantCulture)))
            .ToList();
        return new DataAdapter(DataPipeline.FromData(data).ToDataFrame());
    }

    [Theory]
    [InlineData(ChangepointCost.L2)]
    [InlineData(ChangepointCost.Normal)]
    public async Task NoiseRarelyHasAChange(ChangepointCost cost)
    {
        var report = await new ChangepointAnalyzer().AnalyzeAsync(Noise(500, Columns), new AnalysisOptions { ChangepointCost = cost });

        Assert.Equal(Columns, report.Columns.Count);
        var alarms = report.Columns.Count(c => c.Changepoints.Length > 0);
        Assert.True(alarms <= 10, $"{alarms} of {Columns}");
    }

    [Fact]
    public async Task AShortColumn_IsAnsweredWithoutAnError()
    {
        var warnings = new List<AnalysisWarning>();
        var options = new AnalysisOptions { ChangepointCost = ChangepointCost.Normal };

        await new ChangepointAnalyzer().AnalyzeAsync(Noise(6, 2), options, warnings);

        Assert.DoesNotContain(warnings, w => w.Category != WarningCategory.SkippedForSize);
    }
}
