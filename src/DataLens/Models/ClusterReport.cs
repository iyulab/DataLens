namespace DataLens.Models;

public class ClusterReport
{
    public KMeansReport? KMeans { get; init; }
    public DbscanReport? Dbscan { get; init; }
    public HierarchicalReport? Hierarchical { get; init; }
    public HdbscanReport? Hdbscan { get; init; }

    /// <summary>
    /// Gap statistic 으로 추정한 최적 K. <c>1</c> 은 «뚜렷한 무리가 없다» 이고 <see cref="WarningCategory.NoClusterStructure"/> 경고가 함께 온다.
    /// <c>null</c> 이면 GapStatistic 호출 실패 — K-Means · Hierarchical 은 K=3 으로 계산되고, 그 3 은 자료에서 나온 수가 아니다.
    /// </summary>
    public uint? OptimalK { get; init; }

    /// <summary>
    /// Gap statistic 값 (Tibshirani 2001) — K=1..<see cref="AnalysisOptions.MaxClusters"/> 에 대응.
    /// 인덱스 매핑: <c>GapValues[k - 1]</c> = K=k 의 gap. 길이 = <c>MaxClusters</c>(계산에 쓴 행이 그보다 적으면 행 수).
    /// 값이 클수록 해당 K 에서 클러스터 분리가 균일 분포 대비 양호함을 의미. <c>null</c> 이면 미산출.
    /// </summary>
    public double[]? GapValues { get; init; }

    /// <summary>분석 전에 중앙값으로 채운 결측. 채운 칸이 없으면 null.</summary>
    public ImputationReport? Imputation { get; init; }
}

public class KMeansReport
{
    public uint K { get; init; }
    public double Wcss { get; init; }
    public uint Iterations { get; init; }
    public uint[] Labels { get; init; } = [];
    public List<ClusterSummary> ClusterSizes { get; init; } = [];

    /// <summary>true이면 MiniBatchKMeans로 계산됨, false이면 표준 KMeans.</summary>
    public bool UsedMiniBatch { get; init; }

    /// <summary>
    /// 평균 silhouette score (-1 ~ +1). 클러스터 분리 품질의 정량 지표:
    /// <list type="bullet">
    /// <item>≥ 0.5: 양호한 분리</item>
    /// <item>0.25 ~ 0.5: 약한 구조</item>
    /// <item>&lt; 0.25: 클러스터 구조 불명확</item>
    /// </list>
    /// WCSS 와 달리 K 비교에 사용 가능 (K 단조 감소 아님). singleton/단일 클러스터 점은 평균에서 제외.
    /// <c>null</c> 이면 <see cref="AnalysisOptions.ComputeSilhouette"/> 가 false 이거나, 한 무리(K=1)라 정의되지 않거나, 호출 실패.
    /// </summary>
    public double? SilhouetteAvg { get; init; }

    /// <summary>
    /// 행별 silhouette score (length = 데이터 행 수). singleton/단일 클러스터 점은 0.0.
    /// per-cluster 분포 시각화·작은 클러스터 강조용. <c>null</c> 이면 미산출.
    /// </summary>
    public double[]? SilhouettePerSample { get; init; }
}

public class DbscanReport
{
    public uint NClusters { get; init; }
    public uint NoiseCount { get; init; }
    public int[] Labels { get; init; } = [];
}

public class HierarchicalReport
{
    public uint NClusters { get; init; }
    public uint[] Labels { get; init; } = [];
    public double[] MergeDistances { get; init; } = [];
}

public class HdbscanReport
{
    /// <summary>탐지된 클러스터 수 (노이즈 제외).</summary>
    public uint NClusters { get; init; }

    /// <summary>노이즈로 분류된 데이터 포인트 수.</summary>
    public uint NoiseCount { get; init; }

    /// <summary>클러스터 라벨 (-1 = 노이즈).</summary>
    public int[] Labels { get; init; } = [];

    /// <summary>클러스터 멤버십 확률.</summary>
    public double[] Probabilities { get; init; } = [];
}

public class ClusterSummary
{
    public uint ClusterId { get; init; }
    public int Size { get; init; }
    public double Percentage { get; init; }
}
