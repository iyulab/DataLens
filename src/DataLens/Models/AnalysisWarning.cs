using System.Text.Json.Serialization;
using UAnalytics;
using UInsight;

namespace DataLens.Models;

/// <summary>
/// 분석 중 발생한 비치명적 경고. 해당 분석기는 부분/빈 결과를 반환하고 파이프라인은 계속된다.
/// </summary>
/// <param name="Analyzer">경고를 emit 한 분석기 또는 컴포넌트 이름 (예: "Correlation", "Mahalanobis", "EnumerableSource").</param>
/// <param name="Category">DataLens 자체 카테고리. UInsight 예외는 <see cref="WarningCategory.UpstreamError"/> 로 분류.</param>
/// <param name="Message">사람이 읽을 수 있는 설명. 가능 시 affected column / row 정보를 본문에 포함.</param>
/// <param name="AffectedColumns">사유에 직접 관련된 컬럼 이름들. UI 가 강조 표시하거나 사용자가 제외 결정에 활용.</param>
/// <param name="UpstreamCategory">UInsight 등 외부 origin 의 카테고리 (있는 경우). <see cref="WarningCategory.UpstreamError"/> / <see cref="WarningCategory.SingularCovariance"/> 와 함께 사용.</param>
/// <param name="UpstreamCode">통계 엔진(UInsight · UAnalytics)이 거절에 붙인 안정된 이유 <c>code</c>(예: <c>degenerate_data</c>) — 있는 경우.</param>
public record AnalysisWarning(
    string Analyzer,
    WarningCategory Category,
    string Message,
    IReadOnlyList<string>? AffectedColumns = null,
    [property: JsonConverter(typeof(JsonStringEnumConverter<InsightErrorCategory>))] InsightErrorCategory? UpstreamCategory = null,
    string? UpstreamCode = null
)
{
    /// <summary>
    /// <see cref="InsightException"/> 을 <see cref="AnalysisWarning"/> 으로 변환한다.
    /// UInsight 의 typed category (`DegenerateData` 등) 를 DataLens 도메인 카테고리로 매핑하고,
    /// 원본 enum 은 <see cref="UpstreamCategory"/> 에 보존한다.
    /// </summary>
    public static AnalysisWarning FromInsightException(
        string analyzer,
        InsightException ex,
        IReadOnlyList<string>? affectedColumns = null)
    {
        var category = ex.Category switch
        {
            // UInsight 0.8.1+ 의 DegenerateData 는 분산 0 / collinear / rank-deficient 등을 묶음.
            // DataLens 도메인에서는 SingularCovariance 라벨이 가장 정합 (다변량 inverse 시도 시 발생).
            InsightErrorCategory.DegenerateData => WarningCategory.SingularCovariance,
            _ => WarningCategory.UpstreamError,
        };
        return new AnalysisWarning(
            Analyzer: analyzer,
            Category: category,
            Message: ex.Message,
            AffectedColumns: affectedColumns,
            UpstreamCategory: ex.Category,
            UpstreamCode: ex.ErrorCode);
    }

    /// <summary>
    /// <see cref="AnalyticsException"/>(시계열 · 변화점 엔진의 거절)을 <see cref="AnalysisWarning"/> 으로 변환한다 —
    /// <see cref="WarningCategory.UpstreamError"/>, 엔진의 <c>code</c> 는 <see cref="UpstreamCode"/> 에.
    /// </summary>
    public static AnalysisWarning FromAnalyticsException(
        string analyzer,
        AnalyticsException ex,
        IReadOnlyList<string>? affectedColumns = null) => new(
            Analyzer: analyzer,
            Category: WarningCategory.UpstreamError,
            Message: ex.Message,
            AffectedColumns: affectedColumns,
            UpstreamCode: ex.ErrorCode);

    /// <summary>
    /// 분석기가 한 단계를 건너뛸 때 그 실패를 경고로 남긴다. <see cref="InsightException"/> 은
    /// <see cref="FromInsightException"/> 로, 그 외 예외는 <see cref="WarningCategory.ComputationFailed"/> 로.
    /// 실패를 삼키면 보고서 필드가 조용히 비어 원인이 보이지 않는다.
    /// </summary>
    public static AnalysisWarning FromException(
        string analyzer,
        Exception ex,
        IReadOnlyList<string>? affectedColumns = null) => ex switch
        {
            InsightException ie => FromInsightException(analyzer, ie, affectedColumns),
            AnalyticsException ae => FromAnalyticsException(analyzer, ae, affectedColumns),
            _ => new AnalysisWarning(
                Analyzer: analyzer,
                Category: WarningCategory.ComputationFailed,
                Message: ex.Message,
                AffectedColumns: affectedColumns),
        };
}
