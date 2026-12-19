using System.Globalization;
using DataLens.Adapters;
using DataLens.Analyzers;
using DataLens.Models;
using FilePrepper.Pipeline;

namespace DataLens.Tests;

/// <summary>
/// A column that other columns nearly add up to made permutation importance rank columns the target does not depend on first,
/// with scores far above the R² they are a share of.
/// </summary>
public class ImportanceUnderCollinearityTests
{
    private static string Text(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    private static double Gaussian(Random random) =>
        Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());

    /// <summary>y = 2·strong + weak + noise; p, q, r have nothing to do with y, and total is their sum up to <paramref name="slack"/>.</summary>
    private static async Task<FeatureReport> Analyze(double slack, Action<int, Dictionary<string, string>>? change = null)
    {
        var random = new Random(3);
        var rows = new List<Dictionary<string, string>>();
        for (var i = 0; i < 300; i++)
        {
            double strong = Gaussian(random), weak = Gaussian(random), p = Gaussian(random), q = Gaussian(random), r = Gaussian(random);
            var row = new Dictionary<string, string>
            {
                ["p"] = Text(p),
                ["q"] = Text(q),
                ["r"] = Text(r),
                ["total"] = Text(p + q + r + slack * Gaussian(random)),
                ["strong"] = Text(strong),
                ["weak"] = Text(weak),
                ["y"] = Text(2 * strong + weak + Gaussian(random)),
            };
            change?.Invoke(i, row);
            rows.Add(row);
        }

        return await new FeatureAnalyzer().AnalyzeAsync(
            new DataAdapter(DataPipeline.FromData(rows).ToDataFrame()), new AnalysisOptions { TargetColumn = "y" });
    }

    [Theory]
    [InlineData(0.01)]
    [InlineData(0.0001)]
    [InlineData(0)]
    public async Task Columns_that_determine_one_another_get_no_permutation_ranking_and_the_reason(double slack)
    {
        var report = await Analyze(slack);

        Assert.Null(report.Permutation);
        Assert.Contains("condition number", report.PermutationWithheld);
        Assert.Equal(["strong", "weak"], report.Univariate!.Features.Take(2).Select(feature => feature.Name));
    }

    [Fact]
    public async Task Columns_that_do_not_are_ranked_by_permutation_and_by_the_column_alone_alike()
    {
        var report = await Analyze(slack: 1);

        Assert.Null(report.PermutationWithheld);
        Assert.Equal(["strong", "weak"],
            report.Permutation!.Features.OrderByDescending(feature => feature.Importance).Take(2).Select(feature => feature.Name));
        Assert.Equal(["strong", "weak"], report.Univariate!.Features.Take(2).Select(feature => feature.Name));
    }

    [Fact]
    public async Task A_column_is_scored_on_the_rows_it_has_a_value_in()
    {
        // Nine cells in ten are empty. Filled with the median, the column would be nearly constant and say nothing.
        var report = await Analyze(slack: 1, (i, row) => row["p"] = i % 10 == 0 ? row["y"] : "");

        var sparse = Assert.Single(report.Univariate!.Features, feature => feature.Name == "p");
        Assert.Equal(30, sparse.Rows);
        Assert.Equal(1, sparse.Rho, 12);
    }

    [Fact]
    public async Task Tied_values_share_their_rank_and_a_constant_column_scores_zero()
    {
        // Spearman by hand: x = 1 1 2 3 (ranks 1.5 1.5 3 4), y = 1 3 2 4 (ranks 1 3 2 4): 3.0 / sqrt(4.5 * 5).
        string[] x = ["1", "1", "2", "3"], y = ["1", "3", "2", "4"];
        var rows = Enumerable.Range(0, 4)
            .Select(i => new Dictionary<string, string> { ["x"] = x[i], ["same"] = "5", ["y"] = y[i] }).ToList();
        var report = await new FeatureAnalyzer().AnalyzeAsync(
            new DataAdapter(DataPipeline.FromData(rows).ToDataFrame()), new AnalysisOptions { TargetColumn = "y" });

        var scores = report.Univariate!.Features.ToDictionary(feature => feature.Name, feature => feature.Rho);
        Assert.Equal(3.0 / Math.Sqrt(4.5 * 5), scores["x"], 12);
        Assert.Equal(0, scores["same"]);
    }
}
