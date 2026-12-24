namespace DataLens.Models;

/// <summary>
/// 분석 전에 채운 결측의 기록. 모든 행이 필요한 분석(이상치 · 클러스터링 · PCA · 특성 중요도)은 숫자 열의 결측을 그 열의 중앙값으로 채운다.
/// 많이 채운 열은 흩어짐이 줄고 다른 열과의 상관이 약해지므로, 결과를 읽을 때 함께 본다.
/// </summary>
public class ImputationReport
{
    /// <summary>한 열에서 채운 몫이 이 값을 넘으면 <see cref="WarningCategory.MissingValuesImputed"/> 경고를 낸다.</summary>
    public const double WarningShare = 0.05;

    /// <summary>채운 방법. 언제나 <c>median</c>.</summary>
    public string Method { get; init; } = "median";

    /// <summary>채운 칸의 수.</summary>
    public int FilledCells { get; init; }

    /// <summary>분석이 읽은 모든 칸 중 채운 몫(0..1).</summary>
    public double FilledShare { get; init; }

    /// <summary>채운 칸이 있는 열만, 채운 몫이 큰 순서.</summary>
    public List<ImputedColumn> Columns { get; init; } = [];

    /// <summary>많이 채운 열이 있으면 그 열들을 말하는 경고 하나를 더한다.</summary>
    internal void Warn(string analyzer, ICollection<AnalysisWarning>? warnings)
    {
        var heavy = Columns.Where(c => c.Share > WarningShare).ToList();
        if (warnings is null || heavy.Count == 0) return;

        var worst = heavy[0];
        warnings.Add(new AnalysisWarning(
            Analyzer: analyzer,
            Category: WarningCategory.MissingValuesImputed,
            Message: FormattableString.Invariant(
                $"결측이 {WarningShare:P0} 를 넘는 컬럼 {heavy.Count} 개를 중앙값으로 채우고 분석했습니다 — 가장 많은 {worst.Name} 은 {worst.Filled} 칸({worst.Share:P1}). 채운 컬럼은 흩어짐과 상관이 줄어 보입니다."),
            AffectedColumns: [.. heavy.Select(c => c.Name)]));
    }
}

/// <summary>결측을 채운 한 열.</summary>
public class ImputedColumn
{
    public string Name { get; init; } = "";

    /// <summary>채운 칸의 수.</summary>
    public int Filled { get; init; }

    /// <summary>이 열의 행 중 채운 몫(0..1). 1 이면 값이 하나도 없던 열이다.</summary>
    public double Share { get; init; }

    /// <summary>채운 값 — 있는 값의 중앙값, 값이 하나도 없던 열은 0.</summary>
    public double Value { get; init; }
}
