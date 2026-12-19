using DataLens.CLI.Presenters;
using Spectre.Console;

namespace DataLens.CLI.Tests;

public class ImportancePresentationTests
{
    [Fact]
    public async Task The_ranking_against_the_target_comes_before_the_score_that_does_not_read_it()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.csv");
        var random = new Random(3);
        File.WriteAllLines(path, ["strong,noise,site,y", .. Enumerable.Range(0, 200).Select(i =>
        {
            var strong = random.NextDouble();
            return FormattableString.Invariant($"{strong},{random.NextDouble()},{(i % 2 == 0 ? "north" : "south")},{(2 * strong) + (0.1 * random.NextDouble())}");
        })]);
        var previous = AnsiConsole.Console;
        using var written = new StringWriter();
        try
        {
            var report = await DataLensEngine.FeatureImportance(path, "y");
            AnsiConsole.Console = AnsiConsole.Create(new AnsiConsoleSettings
            {
                Ansi = AnsiSupport.No,
                Out = new AnsiConsoleOutput(written),
            });
            AnalysisPresenter.RenderFeatures(report);
        }
        finally
        {
            AnsiConsole.Console = previous;
            File.Delete(path);
        }

        var text = written.ToString();
        var permutation = text.IndexOf("Permutation Importance", StringComparison.Ordinal);
        var association = text.IndexOf("Association with the target", StringComparison.Ordinal);
        var categorical = text.IndexOf("Categorical features", StringComparison.Ordinal);
        var structure = text.IndexOf("Structure score", StringComparison.Ordinal);
        Assert.True(permutation >= 0 && association >= 0 && categorical >= 0, text);
        Assert.True(structure > permutation && structure > association && structure > categorical, text);
        Assert.Contains("site", text[categorical..structure], StringComparison.Ordinal);
    }
}
