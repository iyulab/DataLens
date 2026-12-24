namespace DataLens.Models;

/// <summary>
/// 변화점(Changepoint) 탐지 결과.
/// </summary>
public class ChangepointReport
{
    /// <summary>컬럼별 변화점 분석 결과.</summary>
    public List<ColumnChangepointResult> Columns { get; init; } = [];

    /// <summary>
    /// 모든 숫자 컬럼을 동시에 본 다변량 변화점 분석 결과.
    /// 단일 숫자 컬럼이거나 데이터가 부족하면 null.
    /// </summary>
    public MultivariateChangepointResult? Multivariate { get; init; }
}

/// <summary>
/// 단일 컬럼의 PELT 변화점 탐지 결과.
/// </summary>
public class ColumnChangepointResult
{
    /// <summary>컬럼명.</summary>
    public string Name { get; init; } = "";

    /// <summary>분석에 쓴 값의 수(결측을 뺀 뒤).</summary>
    public int SampleSize { get; init; }

    /// <summary>변화점마다 새 구간이 시작하는 표의 행 번호(0-based). 결측 행도 세는 번호다.</summary>
    public uint[] Changepoints { get; init; } = [];

    /// <summary>세그먼트 수 (변화점 + 1).</summary>
    public uint NSegments { get; init; }

    /// <summary>세그먼트별 요약 통계.</summary>
    public List<SegmentSummary> Segments { get; init; } = [];
}

/// <summary>
/// 변화점으로 분할된 세그먼트의 요약 통계.
/// </summary>
public class SegmentSummary
{
    /// <summary>세그먼트가 시작하는 표의 행 번호 (inclusive).</summary>
    public int Start { get; init; }

    /// <summary>세그먼트가 끝나는 표의 행 번호 (exclusive).</summary>
    public int End { get; init; }

    /// <summary>세그먼트에 든 값의 수. 결측이 있으면 <see cref="End"/> − <see cref="Start"/> 보다 작다.</summary>
    public int Length { get; init; }

    /// <summary>세그먼트 평균.</summary>
    public double Mean { get; init; }

    /// <summary>세그먼트 표준편차.</summary>
    public double StdDev { get; init; }
}

/// <summary>
/// 다변량 PELT 변화점 탐지 결과.
/// </summary>
public class MultivariateChangepointResult
{
    /// <summary>분석에 사용된 데이터 포인트 수 (NaN 행 제거 후).</summary>
    public int SampleSize { get; init; }

    /// <summary>분석에 포함된 숫자 컬럼 이름 목록.</summary>
    public IReadOnlyList<string> Columns { get; init; } = [];

    /// <summary>공통 변화점마다 새 구간이 시작하는 표의 행 번호(0-based). 분석에서 뺀 결측 행도 세는 번호다.</summary>
    public uint[] Changepoints { get; init; } = [];

    /// <summary>세그먼트 수 (변화점 + 1).</summary>
    public uint NSegments { get; init; }
}
