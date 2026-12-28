using System.Globalization;
using DataLens.Adapters;
using DataLens.Analyzers;
using DataLens.Models;
using FilePrepper.Pipeline;

namespace DataLens.Tests;

/// <summary>
/// A detector's marks belong to rows. Through 0.29.0 they stood at other rows than the scores they came from, and the ensemble count was
/// taken from them; the counts per detector were right, which is why nothing noticed.
/// </summary>
public class OutlierRowsTests
{
    private static readonly int[] Planted = [6, 21, 139];

    private static DataAdapter Table(int rows, Func<int, int, Random, double> cell, int columns)
    {
        var rng = new Random(5);
        var data = Enumerable.Range(0, rows)
            .Select(r => Enumerable.Range(0, columns).ToDictionary(
                c => ((char)('A' + c)).ToString(),
                c => cell(r, c, rng).ToString("R", CultureInfo.InvariantCulture)))
            .ToList();
        return new DataAdapter(DataPipeline.FromData(data).ToDataFrame());
    }

    [Fact]
    public async Task Marks_StandAtTheRowsWhoseScoreIsPastTheThreshold()
    {
        var table = Table(200, (r, c, rng) => rng.NextDouble() + (Planted.Contains(r) ? 40 + 10 * c + r : 0), columns: 3);

        var report = await new OutlierAnalyzer().AnalyzeAsync(table, new AnalysisOptions());

        (double[] Scores, double Threshold, bool[] Marks)[] detectors =
        [
            (report.IsolationForest!.Scores, report.IsolationForest.Threshold, report.IsolationForest.Anomalies),
            (report.Lof!.Scores, report.Lof.Threshold, report.Lof.Anomalies),
            (report.Mahalanobis!.Distances, report.Mahalanobis.Threshold, report.Mahalanobis.Anomalies),
        ];
        foreach (var (scores, threshold, marks) in detectors)
        {
            Assert.Equal(200, marks.Length);
            // Every marked row scores above every unmarked one, on its side of the threshold.
            Assert.All(Enumerable.Range(0, 200), r => Assert.True(marks[r] ? scores[r] >= threshold : scores[r] <= threshold));
        }
        Assert.All(Planted, r => Assert.True(report.IsolationForest.Anomalies[r] && report.Mahalanobis.Anomalies[r]));

        var agreed = Enumerable.Range(0, 200).Count(r => detectors.Count(d => d.Marks[r]) >= 2);
        Assert.Equal(agreed, report.OutlierCount);
        Assert.True(report.OutlierCount >= Planted.Length);
    }

    [Fact]
    public async Task GapValues_AreIndexedByTheirNumberOfClusters()
    {
        var table = Table(150, (r, c, rng) => rng.NextDouble() + (r % 3) * 50 * (c + 1), columns: 2);

        var report = await new ClusterAnalyzer().AnalyzeAsync(table, new AnalysisOptions { MaxClusters = 6 });

        // GapValues[k - 2] is the gap of k clusters. It jumps at the three that are there and barely moves after them.
        var gaps = report.GapValues!;
        Assert.Equal(5, gaps.Length);
        var jump = gaps[1] - gaps[0];
        Assert.True(jump > 1, string.Join(" ", gaps));
        Assert.All(gaps[2..], g => Assert.True(Math.Abs(g - gaps[1]) < jump / 2, string.Join(" ", gaps)));
    }
}
