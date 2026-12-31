using DataLens.Adapters;
using DataLens.Analyzers;
using FilePrepper.Pipeline;

namespace DataLens.Tests;

public class ClusterAnalyzerTests
{
    [Fact]
    public async Task Clustering_AssignsLabels()
    {
        var data = new List<Dictionary<string, string>>();
        var rng = new Random(42);

        // 3개의 명확한 클러스터 생성
        for (int i = 0; i < 30; i++)
            data.Add(new() { ["X"] = (1.0 + rng.NextDouble() * 0.5).ToString(), ["Y"] = (1.0 + rng.NextDouble() * 0.5).ToString() });
        for (int i = 0; i < 30; i++)
            data.Add(new() { ["X"] = (5.0 + rng.NextDouble() * 0.5).ToString(), ["Y"] = (5.0 + rng.NextDouble() * 0.5).ToString() });
        for (int i = 0; i < 30; i++)
            data.Add(new() { ["X"] = (9.0 + rng.NextDouble() * 0.5).ToString(), ["Y"] = (1.0 + rng.NextDouble() * 0.5).ToString() });

        var df = DataPipeline.FromData(data).ToDataFrame();
        var adapter = new DataAdapter(df);
        var options = new AnalysisOptions { MaxClusters = 8 };

        var analyzer = new ClusterAnalyzer();
        var report = await analyzer.AnalyzeAsync(adapter, options);

        Assert.NotNull(report.KMeans);
        Assert.True(report.KMeans.Labels.Length == 90);
    }

    /// The hierarchical report is Ward linkage. It used to pass the code 0,
    /// which is single linkage, under a comment that said Ward.
    [Fact]
    public async Task Hierarchical_UsesWardLinkage()
    {
        var df = DataPipeline.FromData(MakeThreeClusters(rows: 60)).ToDataFrame();
        var adapter = new DataAdapter(df);
        var report = await new ClusterAnalyzer().AnalyzeAsync(adapter, new AnalysisOptions { MaxClusters = 6 });

        Assert.NotNull(report.Hierarchical);
        var matrix = adapter.ToScaledMatrix();
        using var client = new UInsight.InsightClient();
        var k = report.Hierarchical!.NClusters;
        var ward = client.Hierarchical(matrix, UInsight.Linkage.Ward, k);
        var single = client.Hierarchical(matrix, UInsight.Linkage.Single, k);

        Assert.Equal(ward.MergeDistances, report.Hierarchical.MergeDistances);
        Assert.NotEqual(single.MergeDistances, report.Hierarchical.MergeDistances);
    }

    /// Noise has no groups to find, and the report says so instead of naming the least bad K from 2 up.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task ATableWithoutGroups_GetsOneClusterAndAWarning(int seed)
    {
        var rng = new Random(seed);
        var rows = Enumerable.Range(0, 300)
            .Select(_ => Enumerable.Range(0, 3).ToDictionary(c => $"c{c}", _ => rng.NextDouble().ToString("R")))
            .ToList();
        var warnings = new List<DataLens.Models.AnalysisWarning>();

        var report = await new ClusterAnalyzer().AnalyzeAsync(
            new DataAdapter(DataPipeline.FromData(rows).ToDataFrame()), new AnalysisOptions(), warnings);

        Assert.Equal(1u, report.OptimalK);
        Assert.Equal(10, report.GapValues!.Length);
        Assert.Equal(300, Assert.Single(report.KMeans!.ClusterSizes).Size);
        Assert.Null(report.KMeans.SilhouetteAvg);
        Assert.Equal(1u, report.Hierarchical!.NClusters);
        Assert.Single(warnings, w => w.Category == DataLens.Models.WarningCategory.NoClusterStructure);
    }

    /// Columns that move together are not groups.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task CorrelatedColumns_AreNotGroups(int seed)
    {
        var rng = new Random(seed);
        double Normal() => Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble());
        var rows = Enumerable.Range(0, 300)
            .Select(_ =>
            {
                var shared = Normal();
                return Enumerable.Range(0, 3).ToDictionary(c => $"c{c}", _ => (0.9 * shared + 0.44 * Normal()).ToString("R"));
            })
            .ToList();
        var warnings = new List<DataLens.Models.AnalysisWarning>();

        var report = await new ClusterAnalyzer().AnalyzeAsync(
            new DataAdapter(DataPipeline.FromData(rows).ToDataFrame()), new AnalysisOptions(), warnings);

        Assert.Equal(1u, report.OptimalK);
        Assert.Single(warnings, w => w.Category == DataLens.Models.WarningCategory.NoClusterStructure);
    }

    [Fact]
    public async Task ATableWithGroups_IsNotSaidToHaveNone()
    {
        var warnings = new List<DataLens.Models.AnalysisWarning>();

        var report = await new ClusterAnalyzer().AnalyzeAsync(
            new DataAdapter(DataPipeline.FromData(MakeThreeClusters(rows: 90)).ToDataFrame()), new AnalysisOptions(), warnings);

        Assert.Equal(3u, report.OptimalK);
        Assert.DoesNotContain(warnings, w => w.Category == DataLens.Models.WarningCategory.NoClusterStructure);
    }

    /// A clustering step that fails is reported, not swallowed: the analyzer
    /// carries on with its fallback and a warning names the step.
    [Fact]
    public async Task FailingAlgorithm_IsReportedAsWarning()
    {
        var df = DataPipeline.FromData(MakeThreeClusters(rows: 30)).ToDataFrame();
        var warnings = new List<DataLens.Models.AnalysisWarning>();
        var report = await new ClusterAnalyzer().AnalyzeAsync(
            new DataAdapter(df),
            // k range [1, 0] is empty: the gap statistic is refused and the
            // analyzer falls back to K = 3.
            new AnalysisOptions { MaxClusters = 0 },
            warnings);

        Assert.NotNull(report.KMeans);
        Assert.Equal(3u, report.KMeans!.K);
        Assert.Null(report.OptimalK);
        var w = Assert.Single(warnings, w => w.Analyzer == "GapStatistic");
        Assert.Equal(DataLens.Models.WarningCategory.UpstreamError, w.Category);
        Assert.False(string.IsNullOrWhiteSpace(w.Message));
    }

    [Fact]
    public async Task SmallDataset_UsesStandardKMeans()
    {
        var data = MakeThreeClusters(rows: 30);
        var df = DataPipeline.FromData(data).ToDataFrame();
        var adapter = new DataAdapter(df);
        var options = new AnalysisOptions
        {
            MaxClusters = 8,
            MiniBatchKMeansRowThreshold = 10000
        };

        var report = await new ClusterAnalyzer().AnalyzeAsync(adapter, options);

        Assert.NotNull(report.KMeans);
        Assert.False(report.KMeans.UsedMiniBatch, "Standard KMeans should be used below threshold");
    }

    [Fact]
    public async Task LargeDataset_UsesMiniBatchKMeans()
    {
        var data = MakeThreeClusters(rows: 200);
        var df = DataPipeline.FromData(data).ToDataFrame();
        var adapter = new DataAdapter(df);
        var options = new AnalysisOptions
        {
            MaxClusters = 8,
            MiniBatchKMeansRowThreshold = 100  // 인위적으로 낮춰서 분기 강제
        };

        var report = await new ClusterAnalyzer().AnalyzeAsync(adapter, options);

        Assert.NotNull(report.KMeans);
        Assert.True(report.KMeans.UsedMiniBatch, "MiniBatchKMeans should be used above threshold");
        Assert.Equal(600u, (uint)report.KMeans.Labels.Length);
    }

    /// Two groups of different density are two clusters, not many small ones among noise.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Hdbscan_FindsGroupsOfDifferentDensity(int seed)
    {
        var rng = new Random(seed);
        double Normal() => Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble());
        var rows = Enumerable.Range(0, 600)
            .Select(i => i < 300 ? (Centre: 0.0, Spread: 0.3) : (Centre: 12.0, Spread: 1.5))
            .Select(g => Enumerable.Range(0, 2).ToDictionary(c => $"c{c}", _ => (g.Centre + g.Spread * Normal()).ToString("R")))
            .ToList();

        var report = await new ClusterAnalyzer().AnalyzeAsync(
            new DataAdapter(DataPipeline.FromData(rows).ToDataFrame()), new AnalysisOptions { HdbscanMinClusterSize = 5 });

        var labels = report!.Hdbscan!.Labels;
        Assert.Equal(2, labels.Where(l => l >= 0).Distinct().Count());
        Assert.True(labels.Count(l => l < 0) < 60, $"{labels.Count(l => l < 0)} of 600 rows are noise");
        Assert.Empty(labels.Take(300).Where(l => l >= 0).Intersect(labels.Skip(300).Where(l => l >= 0)));
    }

    [Fact]
    public async Task Clustering_PopulatesHdbscan()
    {
        var data = MakeThreeClusters(rows: 30);
        var df = DataPipeline.FromData(data).ToDataFrame();
        var adapter = new DataAdapter(df);
        var options = new AnalysisOptions
        {
            MaxClusters = 8,
            HdbscanMinClusterSize = 5
        };

        var report = await new ClusterAnalyzer().AnalyzeAsync(adapter, options);

        Assert.NotNull(report.Hdbscan);
        Assert.Equal(90, report.Hdbscan.Labels.Length);
        Assert.Equal(90, report.Hdbscan.Probabilities.Length);
    }

    [Fact]
    public async Task KMeans_PopulatesSilhouetteWhenEnabled()
    {
        var data = MakeThreeClusters(rows: 30);
        var df = DataPipeline.FromData(data).ToDataFrame();
        var adapter = new DataAdapter(df);
        var options = new AnalysisOptions
        {
            MaxClusters = 8,
            ComputeSilhouette = true
        };

        var report = await new ClusterAnalyzer().AnalyzeAsync(adapter, options);

        Assert.NotNull(report.KMeans);
        Assert.NotNull(report.KMeans.SilhouetteAvg);
        Assert.InRange(report.KMeans.SilhouetteAvg!.Value, -1.0, 1.0);
        // 잘 분리된 3 cluster — silhouette 가 양호 영역(>0.4)
        Assert.True(report.KMeans.SilhouetteAvg.Value > 0.4,
            $"Expected silhouette > 0.4 for well-separated clusters, got {report.KMeans.SilhouetteAvg.Value}");
        Assert.NotNull(report.KMeans.SilhouettePerSample);
        Assert.Equal(report.KMeans.Labels.Length, report.KMeans.SilhouettePerSample!.Length);
    }

    [Fact]
    public async Task KMeans_SkipsSilhouetteWhenDisabled()
    {
        var data = MakeThreeClusters(rows: 30);
        var df = DataPipeline.FromData(data).ToDataFrame();
        var adapter = new DataAdapter(df);
        var options = new AnalysisOptions
        {
            MaxClusters = 8,
            ComputeSilhouette = false
        };

        var report = await new ClusterAnalyzer().AnalyzeAsync(adapter, options);

        Assert.NotNull(report.KMeans);
        Assert.Null(report.KMeans.SilhouetteAvg);
        Assert.Null(report.KMeans.SilhouettePerSample);
    }

    [Fact]
    public async Task KMeans_SkipsSilhouetteWhenAboveRowThreshold()
    {
        var data = MakeThreeClusters(rows: 30);
        var df = DataPipeline.FromData(data).ToDataFrame();
        var adapter = new DataAdapter(df);
        var options = new AnalysisOptions
        {
            MaxClusters = 8,
            ComputeSilhouette = true,
            SilhouetteRowThreshold = 50  // 90 행이 임계 초과 → skip
        };

        var report = await new ClusterAnalyzer().AnalyzeAsync(adapter, options);

        Assert.NotNull(report.KMeans);
        Assert.Null(report.KMeans.SilhouetteAvg);
    }

    [Fact]
    public async Task MiniBatchKMeansThresholdZero_AlwaysUsesStandardKMeans()
    {
        var data = MakeThreeClusters(rows: 200);
        var df = DataPipeline.FromData(data).ToDataFrame();
        var adapter = new DataAdapter(df);
        var options = new AnalysisOptions
        {
            MaxClusters = 8,
            MiniBatchKMeansRowThreshold = 0  // 0 = 항상 KMeans
        };

        var report = await new ClusterAnalyzer().AnalyzeAsync(adapter, options);

        Assert.NotNull(report.KMeans);
        Assert.False(report.KMeans.UsedMiniBatch);
    }

    private static List<Dictionary<string, string>> MakeThreeClusters(int rows)
    {
        var data = new List<Dictionary<string, string>>();
        var rng = new Random(42);
        for (int i = 0; i < rows; i++)
            data.Add(new() { ["X"] = (1.0 + rng.NextDouble() * 0.5).ToString(), ["Y"] = (1.0 + rng.NextDouble() * 0.5).ToString() });
        for (int i = 0; i < rows; i++)
            data.Add(new() { ["X"] = (5.0 + rng.NextDouble() * 0.5).ToString(), ["Y"] = (5.0 + rng.NextDouble() * 0.5).ToString() });
        for (int i = 0; i < rows; i++)
            data.Add(new() { ["X"] = (9.0 + rng.NextDouble() * 0.5).ToString(), ["Y"] = (1.0 + rng.NextDouble() * 0.5).ToString() });
        return data;
    }
}
