namespace DataLens.Models;

public class FeatureReport
{
    public string? TargetColumn { get; init; }

    /// <summary>
    /// 숫자 피처의 구조 점수(분산과 서로의 중복). <b>타깃을 읽지 않는다</b> — 타깃과의 관계로 매긴 순위는
    /// <see cref="Permutation"/> · <see cref="Univariate"/> · <see cref="Anova"/> · <see cref="MutualInfo"/> 에 있다.
    /// </summary>
    public FeatureImportanceSummary? Importance { get; init; }

    public AnovaSummary? Anova { get; init; }
    public MutualInfoSummary? MutualInfo { get; init; }

    /// <summary>
    /// 숫자 타깃에 대한 숫자 피처의 순열 중요도. 피처들이 서로를 거의 설명하는 표에서는 내지 않는다 —
    /// 그 이유는 <see cref="PermutationWithheld"/> 에 있고, 순위는 <see cref="Univariate"/> 가 준다.
    /// </summary>
    public PermutationSummary? Permutation { get; init; }

    /// <summary>순열 중요도를 내지 않은 이유. 냈거나 애초에 대상이 아니면 null.</summary>
    public string? PermutationWithheld { get; init; }

    /// <summary>
    /// 숫자 타깃과 숫자 피처 하나하나의 순위 상관(Spearman). 열마다 따로 재므로 피처끼리의 공선성에 흔들리지 않는다 —
    /// 대신 여럿이 함께일 때만 드러나는 관계와 단조가 아닌 관계는 보지 못한다.
    /// </summary>
    public UnivariateSummary? Univariate { get; init; }

    /// <summary>
    /// 범주 타깃과 범주 피처 사이의 상호정보량(nat, 우연 수준을 뺀 값 — 두 열을 무작위로 짝지었을 때 추정의 기댓값). <see cref="MutualInfo"/> 는 숫자 피처만 읽으므로
    /// 범주 피처는 여기서 따로 점수를 받는다 — 두 추정기가 달라 같은 눈금이 아니다.
    /// </summary>
    public CategoricalMutualInfoSummary? CategoricalMutualInfo { get; init; }

    /// <summary>
    /// 숫자 타깃과 범주 피처 사이의 상관비(η², 자유도 보정). 숫자 타깃의 <see cref="Permutation"/> 은 숫자 피처만 읽으므로 범주 피처는 여기서
    /// 따로 점수를 받는다 — <see cref="CategoricalMutualInfo"/> 와는 다른 양(타깃 분산 대비 설명 몫)이라 눈금이 같지 않다.
    /// </summary>
    public CategoricalCorrelationRatioSummary? CategoricalCorrelationRatio { get; init; }

    /// <summary>
    /// <see cref="Importance"/> · <see cref="Anova"/> · <see cref="MutualInfo"/> · <see cref="Permutation"/> 전에 중앙값으로 채운 숫자 피처의 결측(타깃은 채우지 않는다).
    /// 채운 칸이 없으면 null. <see cref="Univariate"/> 와 범주 피처의 점수는 채우지 않고 있는 값으로만 잰다.
    /// </summary>
    public ImputationReport? Imputation { get; init; }
}

public class CategoricalCorrelationRatioSummary
{
    public List<CategoricalCorrelationRatioFeatureResult> Features { get; init; } = [];
}

public class CategoricalCorrelationRatioFeatureResult
{
    public string Name { get; init; } = "";
    public int Index { get; init; }

    /// <summary>타깃 분산 중 이 열의 값이 설명하는 몫(0..1, 자유도 보정 — 음수는 0).</summary>
    public double Ratio { get; init; }

    /// <summary>점수에 쓴 행에서 이 열이 가진 서로 다른 값의 수.</summary>
    public int Levels { get; init; }

    /// <summary>점수에 쓴 행 수(열 값과 타깃 숫자가 모두 있는 행).</summary>
    public int Rows { get; init; }
}

public class CategoricalMutualInfoSummary
{
    public List<CategoricalMutualInfoFeatureResult> Features { get; init; } = [];
}

public class CategoricalMutualInfoFeatureResult
{
    public string Name { get; init; } = "";
    public int Index { get; init; }
    public double Mi { get; init; }

    /// <summary>점수에 쓴 행에서 이 열이 가진 서로 다른 값의 수.</summary>
    public int Levels { get; init; }

    /// <summary>점수에 쓴 행 수(열 값과 타깃이 모두 있는 행).</summary>
    public int Rows { get; init; }
}

public class FeatureImportanceSummary
{
    public List<FeatureScore> Scores { get; init; } = [];
    public double ConditionNumber { get; init; }
    public uint LowVarianceCount { get; init; }
    public uint HighCorrPairsCount { get; init; }
}

public class FeatureScore
{
    public string Name { get; init; } = "";
    public int Index { get; init; }
    public double Score { get; init; }
}

public class AnovaSummary
{
    public List<AnovaFeatureResult> Features { get; init; } = [];
    public uint SelectedCount { get; init; }
}

public class AnovaFeatureResult
{
    public string Name { get; init; } = "";
    public int Index { get; init; }
    public double FStatistic { get; init; }
    public double PValue { get; init; }
}

public class MutualInfoSummary
{
    public List<MutualInfoFeatureResult> Features { get; init; } = [];
}

public class MutualInfoFeatureResult
{
    public string Name { get; init; } = "";
    public int Index { get; init; }
    public double Mi { get; init; }
}

public class UnivariateSummary
{
    /// <summary>연관의 세기(|Rho|)가 큰 순서.</summary>
    public List<UnivariateFeatureResult> Features { get; init; } = [];
}

public class UnivariateFeatureResult
{
    public string Name { get; init; } = "";
    public int Index { get; init; }

    /// <summary>타깃과의 Spearman 순위 상관(-1..1). 값이 하나뿐인 열은 0.</summary>
    public double Rho { get; init; }

    /// <summary>점수에 쓴 행 수(열과 타깃이 모두 있는 행 — 결측을 채우지 않는다).</summary>
    public int Rows { get; init; }
}

public class PermutationSummary
{
    /// <summary>
    /// 공선성이 이 조건수에 이르면 순열 중요도를 내지 않는다. 선형 적합은 서로를 설명하는 열들에 크고 상쇄되는 계수를 주고,
    /// 한 열만 섞으면 그 상쇄가 깨져 타깃과 무관한 열이 가장 중요해 보인다. 합성 표(300행 · 2,000행, 무관한 세 열의 합에 가까운 열 하나)에서
    /// 조건수 12 까지는 순위가 스무 번에 열아홉 번 이상 맞았고, 300행에서는 35 부터 스무 번에 네다섯 번 무관한 열이 실제 열을 앞섰다(UInsight 0.44).
    /// </summary>
    public const double MaxConditionNumber = 30;

    /// <summary><see cref="BaselineScore"/> 와 중요도의 단위: 결정계수 R². 중요도는 열을 섞었을 때 R² 가 내려간 폭이다.</summary>
    public const string Metric = "r2";

    public double BaselineScore { get; init; }
    public List<PermutationFeatureResult> Features { get; init; } = [];
}

public class PermutationFeatureResult
{
    public string Name { get; init; } = "";
    public int Index { get; init; }
    public double Importance { get; init; }
    public double StdDev { get; init; }
}
