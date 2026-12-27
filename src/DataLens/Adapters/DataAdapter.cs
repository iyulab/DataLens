using DataLens.Models;
using System.Globalization;
using FilePrepper.Pipeline;

namespace DataLens.Adapters;

/// <summary>
/// FilePrepper DataFrame → UInsight 입력 형식 변환 어댑터.
/// DataFrame의 문자열 데이터를 숫자 행렬로 변환한다.
/// </summary>
public class DataAdapter
{
    private readonly DataFrame _dataFrame;
    private readonly List<string> _effectiveColumns = [];
    private readonly List<string> _numericColumns = [];
    private readonly List<string> _categoricalColumns = [];
    private DataQualityReport? _dataQuality;

    public IReadOnlyList<string> NumericColumns => _numericColumns;
    public IReadOnlyList<string> CategoricalColumns => _categoricalColumns;
    /// <summary>
    /// 분석 대상 컬럼 (Include/Exclude 적용 후). 미적용 시 원본 DataFrame 의 모든 컬럼.
    /// </summary>
    public IReadOnlyList<string> AllColumns => _effectiveColumns;
    /// <summary>
    /// 원본 DataFrame. <see cref="AllColumns"/>/<see cref="ColumnCount"/> 와 컬럼 수가 다를 수 있다 (Include/Exclude 미적용).
    /// </summary>
    public DataFrame DataFrame => _dataFrame;
    public int RowCount => _dataFrame.RowCount;
    public int ColumnCount => _effectiveColumns.Count;

    /// <summary>
    /// 데이터 품질 사전 진단 결과. 첫 접근 시 <see cref="DataQualityScreener.Run"/> 호출 후 캐시.
    /// 분석기들이 SingularCovariance 사전 진단 / ConstantColumns emit 등에 공유 참조한다.
    /// </summary>
    public DataQualityReport DataQuality => _dataQuality ??= DataQualityScreener.Run(this);

    public DataAdapter(DataFrame dataFrame)
        : this(dataFrame, includeColumns: null, excludeColumns: null) { }

    /// <summary>
    /// <paramref name="includeColumns"/> / <paramref name="excludeColumns"/> 로 분석 대상 컬럼을 제한한다.
    /// 둘 다 지정 시 Include 통과 + Exclude 미해당인 컬럼만 numeric/categorical 분류에 포함.
    /// 비-존재 컬럼명은 조용히 무시된다.
    /// </summary>
    public DataAdapter(
        DataFrame dataFrame,
        IReadOnlyList<string>? includeColumns,
        IReadOnlyList<string>? excludeColumns)
    {
        _dataFrame = dataFrame ?? throw new ArgumentNullException(nameof(dataFrame));
        ClassifyColumns(includeColumns, excludeColumns);
    }

    private void ClassifyColumns(
        IReadOnlyList<string>? includeColumns,
        IReadOnlyList<string>? excludeColumns)
    {
        var includeSet = includeColumns is { Count: > 0 }
            ? new HashSet<string>(includeColumns, StringComparer.Ordinal)
            : null;
        var excludeSet = excludeColumns is { Count: > 0 }
            ? new HashSet<string>(excludeColumns, StringComparer.Ordinal)
            : null;

        foreach (var col in _dataFrame.ColumnNames)
        {
            if (includeSet is not null && !includeSet.Contains(col)) continue;
            if (excludeSet is not null && excludeSet.Contains(col)) continue;

            _effectiveColumns.Add(col);

            var values = _dataFrame.GetColumn(col);
            int numericCount = 0;
            int totalNonEmpty = 0;

            foreach (var val in values)
            {
                if (string.IsNullOrWhiteSpace(val)) continue;
                totalNonEmpty++;
                if (double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                    numericCount++;
            }

            // 80% 이상이 숫자이면 숫자 컬럼으로 분류
            if (totalNonEmpty > 0 && (double)numericCount / totalNonEmpty >= 0.8)
                _numericColumns.Add(col);
            else
                _categoricalColumns.Add(col);
        }
    }

    /// <summary>
    /// 지정 컬럼들을 double[,] 행렬로 변환. 컬럼 미지정 시 모든 숫자 컬럼 사용.
    /// 파싱 실패 또는 결측값은 NaN으로 채워진다.
    /// </summary>
    public double[,] ToNumericMatrix(params string[] columns)
    {
        var cols = columns.Length > 0 ? columns : _numericColumns.ToArray();
        if (cols.Length == 0)
            throw new InvalidOperationException("No numeric columns available.");

        var rows = _dataFrame.Rows;
        var matrix = new double[rows.Count, cols.Length];

        for (int j = 0; j < cols.Length; j++)
        {
            int i = 0;
            foreach (var row in rows)
            {
                row.TryGetValue(cols[j], out var val);
                matrix[i, j] = double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : double.NaN;
                i++;
            }
        }

        return matrix;
    }

    /// <summary>
    /// 단일 컬럼 → double[]. 결측값은 NaN.
    /// </summary>
    public double[] ToArray(string column)
    {
        var values = _dataFrame.GetColumn(column);
        return values.Select(v => double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : double.NaN).ToArray();
    }

    /// <summary>
    /// 범주형 컬럼 → uint[] (label encoding).
    /// 고유값을 정렬 후 0부터 인덱싱한다.
    /// </summary>
    public uint[] ToLabels(string column)
    {
        var values = _dataFrame.GetColumn(column).ToList();
        var uniqueValues = values.Where(v => !string.IsNullOrWhiteSpace(v))
                                  .Distinct()
                                  .OrderBy(v => v, StringComparer.Ordinal)
                                  .ToList();
        var labelMap = new Dictionary<string, uint>();
        for (int i = 0; i < uniqueValues.Count; i++)
            labelMap[uniqueValues[i]] = (uint)i;

        return values.Select(v =>
            string.IsNullOrWhiteSpace(v) ? uint.MaxValue : labelMap[v]
        ).ToArray();
    }

    /// <summary>
    /// NaN이 포함된 행을 제거한 clean matrix 반환. 빈 칸뿐 아니라 <c>NaN</c> 이라고 적힌 칸도 결측이다.
    /// </summary>
    public double[,] ToCleanMatrix(params string[] columns) => ToCleanMatrix(out _, columns);

    /// <summary>
    /// <see cref="ToCleanMatrix(string[])"/> 과 같은 행렬과, 남은 각 행이 표의 몇 번째 행(0-based)이었는지.
    /// 결과가 «위치» 인 분석은 이것으로 표의 행 번호를 돌려준다.
    /// </summary>
    internal double[,] ToCleanMatrix(out int[] sourceRows, params string[] columns)
    {
        var all = ToNumericMatrix(columns);
        int nCols = all.GetLength(1);
        var kept = new List<int>();
        for (int i = 0; i < all.GetLength(0); i++)
        {
            bool complete = true;
            for (int j = 0; j < nCols && complete; j++)
                complete = !double.IsNaN(all[i, j]);
            if (complete) kept.Add(i);
        }

        var matrix = new double[kept.Count, nCols];
        for (int i = 0; i < kept.Count; i++)
            for (int j = 0; j < nCols; j++)
                matrix[i, j] = all[kept[i], j];

        sourceRows = [.. kept];
        return matrix;
    }

    /// <summary>
    /// NaN이 포함된 값을 제거한 clean array 반환.
    /// </summary>
    public double[] ToCleanArray(string column) => ToCleanArray(column, out _);

    /// <summary>
    /// <see cref="ToCleanArray(string)"/> 과 같은 배열과, 남은 각 값이 표의 몇 번째 행(0-based)이었는지.
    /// </summary>
    internal double[] ToCleanArray(string column, out int[] sourceRows)
    {
        var all = ToArray(column);
        sourceRows = [.. Enumerable.Range(0, all.Length).Where(i => !double.IsNaN(all[i]))];
        return [.. sourceRows.Select(i => all[i])];
    }

    /// <summary>
    /// DataFrame을 CSV 문자열로 변환 (UInsight ProfileCsv용).
    /// Include/Exclude 가 적용된 effective 컬럼만 export 한다.
    /// </summary>
    public virtual string ToCsvString()
    {
        if (_effectiveColumns.Count == _dataFrame.ColumnCount)
            return _dataFrame.ToCsv();

        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < _effectiveColumns.Count; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append(EscapeCsvCell(_effectiveColumns[i]));
        }
        sb.Append('\n');

        foreach (var row in _dataFrame.Rows)
        {
            for (int i = 0; i < _effectiveColumns.Count; i++)
            {
                if (i > 0) sb.Append(',');
                row.TryGetValue(_effectiveColumns[i], out var val);
                sb.Append(EscapeCsvCell(val ?? string.Empty));
            }
            sb.Append('\n');
        }
        return sb.ToString();
    }

    private static string EscapeCsvCell(string value)
    {
        if (value.IndexOfAny(['"', ',', '\n', '\r']) < 0) return value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    /// <summary>
    /// 결측값을 중앙값으로 대체한 matrix 반환.
    /// 클러스터링, PCA, 이상치 탐지 등 모든 행이 필요한 분석에 사용.
    /// </summary>
    public double[,] ToImputedMatrix(params string[] columns) => ToImputedMatrix(out _, columns);

    /// <summary><see cref="ToImputedMatrix(string[])"/> 과 같은 행렬과, 무엇을 얼마나 채웠는지(채운 칸이 없으면 null).</summary>
    internal double[,] ToImputedMatrix(out ImputationReport? imputation, params string[] columns)
    {
        var cols = columns.Length > 0 ? columns : _numericColumns.ToArray();
        var matrix = ToNumericMatrix(cols);
        int nRows = matrix.GetLength(0);
        var imputed = new List<ImputedColumn>();

        for (int j = 0; j < cols.Length; j++)
        {
            var validValues = new List<double>(nRows);
            for (int i = 0; i < nRows; i++)
            {
                if (!double.IsNaN(matrix[i, j]))
                    validValues.Add(matrix[i, j]);
            }
            if (validValues.Count == nRows) continue;

            // 전부 결측인 열은 대체할 중앙값이 없어 NaN 으로 남고, 네이티브 분석(FeatureImportance · ANOVA · MutualInfo)이 «유한한 수가 아니다» 로
            // 셋 다 실패한다 — 열 하나가 분석 전체를 지운다. 전부 결측인 열은 상수 0 으로 두어 낮은 분산 열로 읽히게 한다(정보가 없는 열이다).
            double fill = 0.0;
            if (validValues.Count > 0)
            {
                validValues.Sort();
                fill = validValues.Count % 2 == 0
                    ? (validValues[validValues.Count / 2 - 1] + validValues[validValues.Count / 2]) / 2.0
                    : validValues[validValues.Count / 2];
            }

            for (int i = 0; i < nRows; i++)
            {
                if (double.IsNaN(matrix[i, j]))
                    matrix[i, j] = fill;
            }

            int filled = nRows - validValues.Count;
            imputed.Add(new ImputedColumn { Name = cols[j], Filled = filled, Share = (double)filled / nRows, Value = fill });
        }

        imputation = imputed.Count == 0 ? null : new ImputationReport
        {
            FilledCells = imputed.Sum(c => c.Filled),
            FilledShare = imputed.Sum(c => c.Filled) / ((double)nRows * cols.Length),
            Columns = [.. imputed.OrderByDescending(c => c.Filled)]
        };
        return matrix;
    }

    /// <summary>
    /// 결측값 대체 + Z-Score 정규화된 matrix 반환.
    /// 클러스터링, PCA 등 스케일에 민감한 분석에 사용.
    /// </summary>
    public double[,] ToScaledMatrix(params string[] columns) => ToScaledMatrix(out _, columns);

    /// <summary><see cref="ToScaledMatrix(string[])"/> 과 같은 행렬과, 무엇을 얼마나 채웠는지(채운 칸이 없으면 null).</summary>
    internal double[,] ToScaledMatrix(out ImputationReport? imputation, params string[] columns)
    {
        var matrix = ToImputedMatrix(out imputation, columns);
        int nRows = matrix.GetLength(0);
        int nCols = matrix.GetLength(1);

        if (nRows < 2) return matrix;

        for (int j = 0; j < nCols; j++)
        {
            // 평균 계산
            double sum = 0;
            for (int i = 0; i < nRows; i++) sum += matrix[i, j];
            double mean = sum / nRows;

            // 표준편차 계산
            double ssq = 0;
            for (int i = 0; i < nRows; i++) ssq += (matrix[i, j] - mean) * (matrix[i, j] - mean);
            double std = Math.Sqrt(ssq / (nRows - 1));

            // 상수 컬럼이면 0으로 설정
            if (std < 1e-10)
            {
                for (int i = 0; i < nRows; i++) matrix[i, j] = 0;
            }
            else
            {
                for (int i = 0; i < nRows; i++) matrix[i, j] = (matrix[i, j] - mean) / std;
            }
        }

        return matrix;
    }
}
