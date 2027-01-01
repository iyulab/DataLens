using System.Globalization;
using System.Text;
using DataLens.Adapters;
using DataLens.Analyzers;

namespace DataLens.Tests;

/// <summary>A number that may stand for "unknown" is named by the profile; a true value, rare or far off, mostly is not.</summary>
public class UnknownCodeScanTests
{
    private static string Codes(IEnumerable<string> cells)
    {
        var scan = new UnknownCodeScan();
        foreach (var cell in cells)
            scan.Add(cell);
        return string.Join(";", scan.Candidates().Select(code => $"{string.Join("/", code.Spellings)}:{code.Count}"));
    }

    private static IEnumerable<string> Times(int count, params string[] cells) => Enumerable.Repeat(cells, count).SelectMany(cell => cell);

    [Fact]
    public void ACodeBesideAScale_IsACandidate()
    {
        Assert.Equal("99:7", Codes([.. Times(50, "1", "2", "3", "4", ""), .. Times(7, "99")]));
        Assert.Equal("9:7", Codes([.. Times(50, "1", "2", "3", "4"), .. Times(7, "9")]));
        Assert.Equal("98:5;99:7", Codes([.. Times(50, "1", "2", "3", "4"), .. Times(5, "98"), .. Times(7, "99")]));
        Assert.Equal("-999:4", Codes([.. Times(4, "-999"), .. Times(50, "10.5", "12", "20")]));
    }

    [Fact]
    public void ACommonCodeBesideARareOne_IsACandidateWithIt()
    {
        Assert.Equal("7777:2;9999:9", Codes([.. Times(50, "60", "70"), .. Times(2, "7777"), .. Times(9, "9999")]));
        Assert.Equal("-8:1;-5:4", Codes([.. Times(50, "0", "1"), .. Times(4, "-5"), "-8"])); // not by how they are written
        Assert.Equal("", Codes([.. Times(50, "1", "2", "3"), "500", "600"])); // two rows: two outliers
    }

    [Fact]
    public void NinesAndSevens_AreCandidates_FromOneRowOn()
    {
        Assert.Equal("9:1", Codes([.. Times(50, "1", "2", "3", "4", "5"), "9"]));
        Assert.Equal("7:1;9:2", Codes([.. Times(50, "1", "2", "3", "4", "5"), "7", "9", "9"]));
        Assert.Equal("777:1;999:1", Codes([.. Times(50, "2.3", "7.1", "14"), "777", "999"]));
        Assert.Equal("-999:1", Codes([.. Times(50, "10.5", "12", "20"), "-999"]));
    }

    [Fact]
    public void NinesAndSevens_AmongTheOtherValues_AreNot()
    {
        Assert.Equal("", Codes([.. Times(50, "1", "2", "3", "4", "5", "6"), "7"])); // the next step of the scale
        Assert.Equal("", Codes([.. Times(50, "1", "2", "3", "4", "5", "6"), "9"])); // nearer than the scale is wide
        Assert.Equal("", Codes([.. Times(50, "0", "40", "600", "902"), "999"]));
        Assert.Equal("", Codes([.. Times(50, "12", "14"), .. Times(9, "7")])); // the least value, and a true one
    }

    [Fact]
    public void AValueManyRowsShare_FarFromAColumnOfManyValues_IsACandidate()
    {
        var days = Enumerable.Range(1, 5000).Select(day => (-day).ToString(CultureInfo.InvariantCulture));

        Assert.Equal("100000:900", Codes([.. days, .. Times(900, "100000")]));
    }

    [Fact]
    public void EverySpellingIsGiven_SoEachCanBeReplaced() =>
        Assert.Equal("99/99.0:6", Codes([.. Times(50, "1", "2", "3"), .. Times(3, "99", "99.0")]));

    [Fact]
    public void AColumnWithoutOne_HasNone()
    {
        Assert.Equal("", Codes(Times(50, "0", "1")));
        Assert.Equal("", Codes([.. Times(50, "0"), .. Times(9, "100")])); // two values: no scale to be far from
        Assert.Equal("", Codes([.. Times(50, "1", "2", "3"), "5000"])); // one row: an outlier
        Assert.Equal("", Codes([.. Times(5, "1", "2", "3"), .. Times(90, "99")])); // most of the rows
        Assert.Equal("", Codes([.. Times(50, "1", "2", "3", "4", "5"), .. Times(5, "8")])); // not far
        Assert.Equal("", Codes(Enumerable.Range(1, 99).SelectMany(i => Times(3, i.ToString(CultureInfo.InvariantCulture)))));
        Assert.Equal("", Codes(["NaN", "", "text"]));
    }

    [Fact]
    public void ALongTailOfRoundedAmounts_HasNone()
    {
        for (var seed = 0; seed < 50; seed++)
        {
            var random = new Random(seed);
            var amounts = Enumerable.Range(0, 2000).Select(_ =>
            {
                var normal = Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
                return (Math.Round(Math.Exp(10 + 1.5 * normal) / 1000) * 1000).ToString(CultureInfo.InvariantCulture);
            });

            Assert.Equal("", Codes(amounts));
        }
    }

    [Fact]
    public async Task TheProfileNamesThem_ByEitherRoute()
    {
        var path = Path.GetTempFileName() + ".csv";
        try
        {
            var csv = new StringBuilder("id,grade,note\n");
            for (var i = 0; i < 400; i++)
                csv.Append(CultureInfo.InvariantCulture, $"{i},{(i % 20 == 0 ? 99 : i % 4 + 1)},\"a, {i % 7}\"\n");
            await File.WriteAllTextAsync(path, csv.ToString());

            foreach (var report in new[] { FileProfiler.TryProfile(path)!, await DataLensEngine.Profile(path, new CsvLoadOptions()) })
            {
                var code = Assert.Single(report.Columns.Single(column => column.Name == "grade").UnknownCodes);
                Assert.Equal((99d, 20L), (code.Value, code.Count));
                Assert.All(report.Columns.Where(column => column.Name != "grade"), column => Assert.Empty(column.UnknownCodes));
            }
        }
        finally
        {
            File.Delete(path);
        }
    }
}
