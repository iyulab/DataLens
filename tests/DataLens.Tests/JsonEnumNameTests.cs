using System.Reflection;
using System.Text.Json;
using DataLens.Models;
using DataLens.Serialization;
using UInsight;

namespace DataLens.Tests;

/// A number for an enumeration can be read only with the C# type at hand, and changes meaning when the members are reordered.
public class JsonEnumNameTests
{
    [Fact]
    public void EveryEnumAReportCarries_IsWrittenByName_WhateverTheOptions()
    {
        var enums = Reached(typeof(AnalysisResult), []).Concat(Reached(typeof(AnalysisWarning), [])).Where(t => t.Assembly == typeof(AnalysisResult).Assembly)
            .Distinct().ToList();

        Assert.Contains(typeof(DistributionShape), enums);
        Assert.Contains(typeof(CorrelationMethod), enums);
        Assert.Contains(typeof(UnivariateOutlierMethod), enums);
        Assert.Contains(typeof(UnivariateSpreadMeasure), enums);
        Assert.Contains(typeof(WarningCategory), enums);
        Assert.All(enums, type =>
        {
            var value = Enum.GetValues(type).GetValue(0)!;
            Assert.Equal($"\"{value}\"", JsonSerializer.Serialize(value, type));
        });
    }

    [Fact]
    public void AWarning_NamesItsCategoryAndTheEnginesOne()
    {
        var warning = new AnalysisWarning("X", WarningCategory.UpstreamError, "m", UpstreamCategory: InsightErrorCategory.DegenerateData);

        var json = JsonExporter.Serialize(warning);

        Assert.Contains("\"category\": \"UpstreamError\"", json);
        Assert.Contains("\"upstreamCategory\": \"DegenerateData\"", json);
        Assert.DoesNotContain("upstreamCategory", JsonExporter.Serialize(warning with { UpstreamCategory = null }));
    }

    /// The enum types a type's public properties lead to, through the generic arguments and elements of collections.
    private static IEnumerable<Type> Reached(Type type, HashSet<Type> seen)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (!seen.Add(type))
            yield break;
        if (type.IsEnum)
        {
            yield return type;
            yield break;
        }
        var next = type.GetGenericArguments().ToList();
        if (type.GetElementType() is { } element)
            next.Add(element);
        if (type.Assembly == typeof(AnalysisResult).Assembly)
            next.AddRange(type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.PropertyType));
        foreach (var found in next.SelectMany(t => Reached(t, seen)))
            yield return found;
    }
}
