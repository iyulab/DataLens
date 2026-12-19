using System.Text;
using DataLens.Adapters;
using FilePrepper.Pipeline;

namespace DataLens.Tests;

public class CsvBridgeTests : IDisposable
{
    private readonly string _tempDir;

    static CsvBridgeTests()
    {
        // CP949 (codepage 949) is provided by CodePagesEncodingProvider on .NET (it is not in the
        // default Encoding registry). FilePrepper 0.7.0 registers this internally for its CSV reader,
        // but our test fixtures call Encoding.GetEncoding(...) directly to *write* CP949 bytes.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public CsvBridgeTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"datalens-csvbridge-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
        GC.SuppressFinalize(this);
    }

    private string WriteCsv(string name, string contents)
    {
        var path = Path.Combine(_tempDir, name);
        File.WriteAllText(path, contents);
        return path;
    }

    [Fact]
    public async Task LoadAsync_DefaultOptions_PreservesDuplicateRows()
    {
        // Two identical rows + one unique row.
        var path = WriteCsv("dup.csv", "x,y\n1,2\n1,2\n3,4\n");

        var df = await CsvBridge.LoadAsync(path);

        Assert.Equal(3, df.RowCount);
    }

    [Fact]
    public async Task LoadAsync_OptInRemoveDuplicates_DropsExactDuplicateRows()
    {
        var path = WriteCsv("dup.csv", "x,y\n1,2\n1,2\n3,4\n");

        var df = await CsvBridge.LoadAsync(path, new CsvLoadOptions { RemoveDuplicateRows = true });

        Assert.Equal(2, df.RowCount);
    }

    [Fact]
    public async Task LoadAsync_DefaultOptions_ProfileReportsActualDuplicateRowCount()
    {
        var path = WriteCsv("profile-dup.csv", "x,y\n1,2\n1,2\n1,2\n3,4\n");

        var result = await DataLensEngine.Analyze(path, new AnalysisOptions
        {
            IncludeProfiling = true,
            IncludeDescriptive = false,
            IncludeCorrelation = false,
            IncludeRegression = false,
            IncludeDistribution = false,
            IncludeClustering = false,
            IncludeOutliers = false,
            IncludeFeatures = false,
            IncludePca = false,
            IncludeChangepoints = false
        });

        // Without silent dedup, ProfileReport must observe all 4 input rows.
        // (Pre-0.6.0 it would have reported 2 — the bug this PR fixes.)
        Assert.NotNull(result.Profile);
        Assert.Equal(4, result.Profile!.RowCount);
    }

    [Fact]
    public async Task LoadAsync_FileNotFound_Throws()
    {
        var path = Path.Combine(_tempDir, "missing.csv");

        await Assert.ThrowsAsync<FileNotFoundException>(() => CsvBridge.LoadAsync(path));
    }

    [Fact]
    public async Task LoadAsync_Cp949Encoding_RoundTripsKoreanText()
    {
        var cp949 = Encoding.GetEncoding(949);
        var path = Path.Combine(_tempDir, "cp949.csv");
        File.WriteAllBytes(path, cp949.GetBytes("이름,점수\n홍길동,95\n임꺽정,87\n"));

        var df = await CsvBridge.LoadAsync(path, new CsvLoadOptions { Encoding = "cp949" });

        Assert.Equal(2, df.RowCount);
        Assert.Contains("이름", df.ColumnNames);
        Assert.Contains("점수", df.ColumnNames);
        Assert.Equal("홍길동", df.Rows[0]["이름"]);
        Assert.Equal("임꺽정", df.Rows[1]["이름"]);
    }

    [Fact]
    public async Task LoadAsync_AutoEncoding_DetectsCp949WithoutBom()
    {
        var cp949 = Encoding.GetEncoding(949);
        var path = Path.Combine(_tempDir, "auto.csv");
        File.WriteAllBytes(path, cp949.GetBytes("이름,점수\n홍길동,95\n"));

        // Default options use Encoding="auto" — must succeed without an explicit codepage.
        var df = await CsvBridge.LoadAsync(path);

        Assert.Equal(1, df.RowCount);
        Assert.Equal("홍길동", df.Rows[0]["이름"]);
    }

    [Fact]
    public async Task LoadAsync_XlsxExtension_RoutesToExcelReaderNotCsvFallback()
    {
        var path = Path.Combine(_tempDir, "sales.xlsx");
        var rows = new List<Dictionary<string, string>>
        {
            new() { ["region"] = "Seoul", ["amount"] = "100" },
            new() { ["region"] = "Busan", ["amount"] = "200" },
        };
        await DataPipeline.FromData(rows).ToExcelAsync(path);

        var df = await CsvBridge.LoadAsync(path);

        Assert.Equal(2, df.RowCount);
        Assert.Contains("region", df.ColumnNames);
        Assert.Equal("Seoul", df.Rows[0]["region"]);
        Assert.Equal("Busan", df.Rows[1]["region"]);
    }

    [Theory]
    [InlineData(".xlsm")]
    [InlineData(".xltx")]
    public async Task LoadAsync_reads_every_workbook_extension(string extension)
    {
        var workbook = Path.Combine(_tempDir, "sales.xlsx");
        await DataPipeline.FromData([new() { ["region"] = "Seoul", ["amount"] = "100" }]).ToExcelAsync(workbook);
        var path = Path.ChangeExtension(workbook, extension);
        File.Copy(workbook, path);

        var df = await CsvBridge.LoadAsync(path);

        Assert.Equal("Seoul", Assert.Single(df.Rows)["region"]);
    }

    [Fact]
    public async Task LoadAsync_reads_json_lines_and_svmlight()
    {
        var lines = Path.Combine(_tempDir, "sales.jsonl");
        File.WriteAllText(lines, "{\"region\":\"Seoul\",\"amount\":100}\n{\"region\":\"Busan\",\"amount\":200}\n");
        var svm = Path.Combine(_tempDir, "rank.svm");
        File.WriteAllText(svm, "1 1:0.5 2:3\n0 1:0.25 2:4\n");

        var fromLines = await CsvBridge.LoadAsync(lines);
        var fromSvm = await CsvBridge.LoadAsync(svm);

        Assert.Equal(["100", "200"], fromLines.Rows.Select(r => r["amount"]));
        Assert.Equal(["1", "0"], fromSvm.Rows.Select(r => r["label"]));
    }

    [Fact]
    public async Task LoadAsync_UnknownExtension_ThrowsInsteadOfSilentCsvFallback()
    {
        // Pre-fix behavior silently parsed this as CSV; a binary/unrecognized format
        // must fail loudly instead of returning a garbage DataFrame.
        var path = Path.Combine(_tempDir, "data.png");
        File.WriteAllText(path, "not actually csv content");

        await Assert.ThrowsAsync<NotSupportedException>(() => CsvBridge.LoadAsync(path));
    }
}
