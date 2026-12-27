using System.Globalization;
using DataLens.Adapters;
using DataLens.Analyzers;
using DataLens.Models;
using FilePrepper.Pipeline;

namespace DataLens.Tests;

/// <summary>An analysis that fills missing values says how many it filled, where and with what.</summary>
public class ImputationDisclosureTests
{
    private const int Rows = 100;

    /// <summary>"half" misses every second value, "few" the first three, "whole" and "target" none.</summary>
    private static DataAdapter Table(bool gaps = true)
    {
        var rng = new Random(7);
        string Value() => rng.NextDouble().ToString("F4", CultureInfo.InvariantCulture);
        var data = new List<Dictionary<string, string>>();
        for (int i = 0; i < Rows; i++)
            data.Add(new()
            {
                ["half"] = gaps && i % 2 == 0 ? "" : Value(),
                ["few"] = gaps && i < 3 ? "" : Value(),
                ["whole"] = Value(),
                ["target"] = Value()
            });
        return new DataAdapter(DataPipeline.FromData(data).ToDataFrame());
    }

    private static async Task<List<(string Analyzer, ImputationReport? Imputation)>> RunAll(
        DataAdapter adapter, AnalysisOptions options, List<AnalysisWarning> warnings) =>
    [
        ("Outlier", (await new OutlierAnalyzer().AnalyzeAsync(adapter, options, warnings)).Imputation),
        ("Clustering", (await new ClusterAnalyzer().AnalyzeAsync(adapter, options, warnings)).Imputation),
        ("Pca", (await new PcaAnalyzer().AnalyzeAsync(adapter, options, warnings)).Imputation),
        ("Features", (await new FeatureAnalyzer().AnalyzeAsync(adapter, options, warnings)).Imputation)
    ];

    [Fact]
    public async Task EveryAnalysisThatFills_ReportsTheCellsAndWarnsOfTheHeavyColumn()
    {
        var adapter = Table();
        var warnings = new List<AnalysisWarning>();

        foreach (var (analyzer, imputation) in await RunAll(adapter, new AnalysisOptions { TargetColumn = "target" }, warnings))
        {
            Assert.NotNull(imputation);
            Assert.Equal("median", imputation.Method);
            Assert.Equal(53, imputation.FilledCells);
            Assert.Equal(["half", "few"], imputation.Columns.Select(c => c.Name));
            Assert.Equal((50, 0.5), (imputation.Columns[0].Filled, imputation.Columns[0].Share));

            var present = adapter.ToCleanArray("half").Order().ToArray();
            Assert.Equal((present[24] + present[25]) / 2, imputation.Columns[0].Value, 12);

            // The target is no feature, so its cells are not among those the feature analysis read.
            Assert.Equal(53.0 / (Rows * (analyzer == "Features" ? 3 : 4)), imputation.FilledShare, 12);

            var warning = Assert.Single(warnings, w => w.Analyzer == analyzer && w.Category == WarningCategory.MissingValuesImputed);
            Assert.Equal(["half"], warning.AffectedColumns);
        }
    }

    [Fact]
    public async Task ACompleteTable_ReportsNothing()
    {
        var warnings = new List<AnalysisWarning>();
        Assert.All(await RunAll(Table(gaps: false), AnalysisOptions.Default, warnings), r => Assert.Null(r.Imputation));
        Assert.DoesNotContain(warnings, w => w.Category == WarningCategory.MissingValuesImputed);
    }

    [Fact]
    public async Task ATargetWithGaps_IsNotReportedAsAFilledFeature()
    {
        var report = await new FeatureAnalyzer().AnalyzeAsync(Table(), new AnalysisOptions { TargetColumn = "half" });
        Assert.Equal(["few"], report.Imputation!.Columns.Select(c => c.Name));
    }

    [Fact]
    public async Task IsolationForest_CarriesTheShareThatSetItsCount()
    {
        var forest = (await new OutlierAnalyzer().AnalyzeAsync(Table(gaps: false), new AnalysisOptions { OutlierContamination = 0.2 })).IsolationForest!;
        Assert.Equal(0.2, forest.Contamination);
        Assert.Equal(20u, forest.AnomalyCount);
    }
}
