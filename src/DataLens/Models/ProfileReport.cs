namespace DataLens.Models;

public class ProfileReport
{
    public int RowCount { get; init; }
    public int ColumnCount { get; init; }
    public List<ColumnProfile> Columns { get; init; } = [];
}

public class ColumnProfile
{
    public string Name { get; init; } = "";
    public int Index { get; init; }
    public string DataType { get; init; } = "unknown";
    public long ValidCount { get; init; }
    public long NullCount { get; init; }
    public double NullPercentage { get; init; }
    public double? Mean { get; init; }
    public double? StdDev { get; init; }
    public double? Min { get; init; }
    public double? Max { get; init; }

    /// <summary>
    /// Numbers of a numeric column that may stand for "unknown" or "not applicable": one value, or two, far from all the others and shared
    /// by several rows (<c>99</c> on a scale of 1 to 4). Candidates only - one may be a true value, and an empty list does
    /// not mean that the column has no such code.
    /// </summary>
    public List<UnknownCodeCandidate> UnknownCodes { get; init; } = [];
}

/// <summary>A number that may stand for "unknown" in its column.</summary>
public class UnknownCodeCandidate
{
    public double Value { get; init; }

    /// <summary>The rows that have it.</summary>
    public long Count { get; init; }

    /// <summary>How the cells write it (<c>99</c>, <c>99.0</c>): what to look for when replacing them.</summary>
    public List<string> Spellings { get; init; } = [];
}
