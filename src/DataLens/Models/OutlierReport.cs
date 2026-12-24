namespace DataLens.Models;

public class OutlierReport
{
    public IsolationForestReport? IsolationForest { get; init; }
    public LofReport? Lof { get; init; }
    public MahalanobisReport? Mahalanobis { get; init; }

    /// <summary>
    /// 단변량 (per-column) outlier 검출 결과 — Tukey IQR / 3σ / Hampel 각 방법별 컬럼 사전.
    /// 다변량 IF/LOF/Mahalanobis 와 직교 — 컬럼별 fence 기반 가시성 보강.
    /// </summary>
    public UnivariateOutlierReport? Univariate { get; init; }

    /// <summary>분석 전에 중앙값으로 채운 결측. 채운 칸이 없으면 null.</summary>
    public ImputationReport? Imputation { get; init; }

    public int TotalRows { get; init; }
    public int OutlierCount { get; init; }
    public double OutlierPercentage { get; init; }
}

/// <summary>
/// Isolation Forest 결과. 행의 순서를 매기는 분석이다 — <see cref="Scores"/> 가 답이고, <see cref="Anomalies"/> 는 점수가 가장 높은
/// <see cref="Contamination"/> 몫의 행에 붙인 표시다.
/// </summary>
public class IsolationForestReport
{
    /// <summary>행마다의 이상 점수(0..1). 높을수록 다른 행과 떨어져 있다.</summary>
    public double[] Scores { get; init; } = [];

    /// <summary>점수가 가장 높은 <see cref="Contamination"/> 몫에 든 행.</summary>
    public bool[] Anomalies { get; init; } = [];

    /// <summary>표시한 행의 수. 설정한 몫이 정하는 수이지 찾아낸 이상의 양이 아니다 — 이상이 없는 표에서도 같은 수가 나온다.</summary>
    public uint AnomalyCount { get; init; }

    /// <summary>표시한 행과 나머지를 가른 점수.</summary>
    public double Threshold { get; init; }

    /// <summary>이상으로 표시하도록 설정한 행의 몫(<see cref="AnalysisOptions.OutlierContamination"/>).</summary>
    public double Contamination { get; init; }
}

public class LofReport
{
    public double[] Scores { get; init; } = [];
    public bool[] Anomalies { get; init; } = [];
    public uint AnomalyCount { get; init; }
    public double Threshold { get; init; }
}

public class MahalanobisReport
{
    public double[] Distances { get; init; } = [];
    public bool[] Anomalies { get; init; } = [];
    public uint OutlierCount { get; init; }
    public double Threshold { get; init; }
}
