using DataLens.Adapters;
using DataLens.Models;
using UInsight;

namespace DataLens.Analyzers;

public class ClusterAnalyzer : IAnalyzer<ClusterReport>
{
    public Task<ClusterReport> AnalyzeAsync(
        DataAdapter adapter,
        AnalysisOptions options,
        ICollection<AnalysisWarning>? warnings = null)
    {
        // 클러스터링은 스케일에 민감 → 결측값 대체 + Z-Score 정규화
        var matrix = adapter.ToScaledMatrix(out var imputation);
        if (matrix.GetLength(0) < 3 || matrix.GetLength(1) < 1)
            return Task.FromResult(new ClusterReport());
        imputation?.Warn("Clustering", warnings);

        using var client = new InsightClient();

        // GapStatistic으로 최적 K 탐색
        uint? optimalK = null;
        double[]? gapValues = null;
        try
        {
            // 탐색은 K=1 부터 — «나누지 않는 것» 과 견줘야 무리가 없는 자료에 «없다» 고 답할 수 있다.
            // 탐색 상한은 MaxClusters 이되 행 수를 넘지 않는다 — UInsight 0.26 부터
            // 행 수보다 큰 k_max 는 조정되지 않고 거절된다.
            var gapMatrix = SampleRows("GapStatistic", matrix, options.GapStatisticMaxRows, warnings);
            uint kMax = Math.Min(options.MaxClusters, (uint)gapMatrix.GetLength(0));
            var gap = client.GapStatistic(gapMatrix, 1, kMax);
            optimalK = gap.BestK;
            gapValues = gap.GapValues;
            if (gap.BestK == 1 && kMax > 1)
                warnings?.Add(new AnalysisWarning(
                    Analyzer: "Clustering",
                    Category: WarningCategory.NoClusterStructure,
                    Message: $"뚜렷한 무리가 없음 — gap statistic 이 K=1..{kMax} 에서 1 을 골랐다. K-Means · Hierarchical 은 모든 행을 한 무리로 둔다."));
        }
        catch (Exception ex)
        {
            // GapStatistic 실패 시 기본 K=3 으로 계속한다 — 그 사실을 경고로 남긴다
            warnings?.Add(AnalysisWarning.FromException("GapStatistic", ex));
        }

        uint k = optimalK ?? 3;

        // K-Means
        KMeansReport? kmeansReport = null;
        try
        {
            // KMeans / MiniBatchKMeans 자동 분기
            bool useMiniBatch = options.MiniBatchKMeansRowThreshold > 0
                && (uint)matrix.GetLength(0) >= options.MiniBatchKMeansRowThreshold;
            var kmeans = useMiniBatch
                ? client.MiniBatchKMeans(matrix, k)
                : client.KMeans(matrix, k);
            var clusterSizes = kmeans.Labels
                .GroupBy(l => l)
                .Select(g => new ClusterSummary
                {
                    ClusterId = g.Key,
                    Size = g.Count(),
                    Percentage = (double)g.Count() / kmeans.Labels.Length * 100
                })
                .OrderBy(s => s.ClusterId)
                .ToList();

            // silhouette 산출 — O(n²) 이므로 옵션 + 행 수 임계로 보호.
            double? silhouetteAvg = null;
            double[]? silhouettePerSample = null;
            if (options.ComputeSilhouette
                && kmeans.K >= 2
                && (options.SilhouetteRowThreshold == 0
                    || (uint)matrix.GetLength(0) <= options.SilhouetteRowThreshold)
                && !PairwiseWork.Skip("Silhouette", options, matrix.GetLength(0), matrix.GetLength(1), warnings))
            {
                try
                {
                    var sil = client.Silhouette(matrix, kmeans.Labels, kmeans.K);
                    silhouetteAvg = sil.Avg;
                    silhouettePerSample = sil.PerSample;
                }
                catch (InsightException ex)
                {
                    warnings?.Add(AnalysisWarning.FromInsightException("Silhouette", ex));
                }
            }

            kmeansReport = new KMeansReport
            {
                K = kmeans.K,
                Wcss = kmeans.Wcss,
                Iterations = kmeans.Iterations,
                Labels = kmeans.Labels,
                ClusterSizes = clusterSizes,
                UsedMiniBatch = useMiniBatch,
                SilhouetteAvg = silhouetteAvg,
                SilhouettePerSample = silhouettePerSample
            };
        }
        catch (Exception ex)
        {
            warnings?.Add(AnalysisWarning.FromException("KMeans", ex));
        }

        // DBSCAN
        DbscanReport? dbscanReport = null;
        if (!SkippedForSize("DBSCAN", nameof(AnalysisOptions.DbscanRowThreshold), options.DbscanRowThreshold, matrix.GetLength(0), "시간이 행 수보다 빠르게 는다", warnings)
            && !PairwiseWork.Skip("DBSCAN", options, matrix.GetLength(0), matrix.GetLength(1), warnings))
        {
            try
            {
                var dbscan = client.Dbscan(matrix, 0.5, 5);
                dbscanReport = new DbscanReport
                {
                    NClusters = dbscan.NClusters,
                    NoiseCount = dbscan.NoiseCount,
                    Labels = dbscan.Labels
                };
            }
            catch (Exception ex)
            {
                warnings?.Add(AnalysisWarning.FromException("DBSCAN", ex));
            }
        }

        // Hierarchical
        HierarchicalReport? hierarchicalReport = null;
        if (!SkippedForSize("Hierarchical", nameof(AnalysisOptions.HierarchicalRowThreshold), options.HierarchicalRowThreshold, matrix.GetLength(0), "압축 거리 행렬 n(n−1)/2", warnings))
        {
            try
            {
                var hier = client.Hierarchical(matrix, Linkage.Ward, k);
                hierarchicalReport = new HierarchicalReport
                {
                    NClusters = hier.NClusters,
                    Labels = hier.Labels,
                    MergeDistances = hier.MergeDistances
                };
            }
            catch (Exception ex)
            {
                warnings?.Add(AnalysisWarning.FromException("Hierarchical", ex));
            }
        }

        // HDBSCAN
        HdbscanReport? hdbscanReport = null;
        if (!SkippedForSize("HDBSCAN", nameof(AnalysisOptions.HdbscanRowThreshold), options.HdbscanRowThreshold, matrix.GetLength(0), "행 수에 O(n²)", warnings)
            && !PairwiseWork.Skip("HDBSCAN", options, matrix.GetLength(0), matrix.GetLength(1), warnings))
        {
            try
            {
                uint minSamples = options.HdbscanMinSamples == 0
                    ? options.HdbscanMinClusterSize
                    : options.HdbscanMinSamples;
                var hdb = client.Hdbscan(matrix, options.HdbscanMinClusterSize, minSamples);
                hdbscanReport = new HdbscanReport
                {
                    NClusters = hdb.NClusters,
                    NoiseCount = hdb.NoiseCount,
                    Labels = hdb.Labels,
                    Probabilities = hdb.Probabilities
                };
            }
            catch (Exception ex)
            {
                warnings?.Add(AnalysisWarning.FromException("HDBSCAN", ex));
            }
        }

        return Task.FromResult(new ClusterReport
        {
            OptimalK = optimalK,
            GapValues = gapValues,
            KMeans = kmeansReport,
            Dbscan = dbscanReport,
            Hierarchical = hierarchicalReport,
            Hdbscan = hdbscanReport,
            Imputation = imputation
        });
    }

    /// <summary>
    /// 행이 <paramref name="maxRows"/> 를 넘으면 고르게 떨어진 <paramref name="maxRows"/> 행(결정적)만 돌려주고 경고를 남긴다. 0 은 상한 없음.
    /// </summary>
    private static double[,] SampleRows(string analyzer, double[,] matrix, uint maxRows, ICollection<AnalysisWarning>? warnings)
    {
        int rows = matrix.GetLength(0), cols = matrix.GetLength(1);
        if (maxRows == 0 || (uint)rows <= maxRows)
            return matrix;
        int take = (int)maxRows;
        var sample = new double[take, cols];
        for (int i = 0; i < take; i++)
        {
            int source = (int)((long)i * rows / take);
            for (int j = 0; j < cols; j++)
                sample[i, j] = matrix[source, j];
        }
        warnings?.Add(new AnalysisWarning(
            Analyzer: analyzer,
            Category: WarningCategory.SkippedForSize,
            Message: $"행 수 {rows} 가 GapStatisticMaxRows({maxRows}) 를 넘어 고르게 떨어진 {take} 행만으로 {analyzer} 를 계산함. GapStatisticMaxRows = 0 이면 모든 행."));
        return sample;
    }

    /// <summary>행 수가 <paramref name="threshold"/> 를 넘으면 경고를 남기고 true(건너뜀). 0 은 임계 없음.</summary>
    private static bool SkippedForSize(string analyzer, string option, uint threshold, int rows, string why, ICollection<AnalysisWarning>? warnings)
    {
        if (threshold == 0 || (uint)rows <= threshold)
            return false;
        warnings?.Add(new AnalysisWarning(
            Analyzer: analyzer,
            Category: WarningCategory.SkippedForSize,
            Message: $"행 수 {rows} 가 {option}({threshold}) 를 넘어 {analyzer} 를 건너뜀 ({why}). {option} = 0 이면 항상 실행."));
        return true;
    }
}
