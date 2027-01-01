using System.Globalization;
using DataLens.Models;

namespace DataLens.Analyzers;

/// <summary>
/// Reads one numeric column's cells for a number that may stand for "unknown" or "not applicable" — <c>99</c> on a scale of 1 to 4,
/// <c>100000</c> among day counts that are all below zero. Such a code lies at an end of the column, so the few values at each end and
/// their rows are all that is held, however many rows there are.
/// </summary>
/// <remarks>
/// Candidates are one value, or the last two, at one end of the column that are together in under half of the rows with a number, by
/// either of two signs.
/// <list type="bullet">
/// <item>Distance: the gap to the next value is over <see cref="FarOff"/> times the range of all the others (once that range, when they
/// are written as nines only), and one of them is in at least <see cref="LeastRows"/> rows, which an outlier is not. A common code
/// (9999 "does not know") often lies beyond a rare one (7777 "refused").</item>
/// <item>Spelling: each is written as nines or sevens only, both with as many digits, the outermost is as far from the next value as the
/// range of all the others, and there is room for a value between. One row is enough.</item>
/// </list>
/// They are candidates only: nothing in the numbers tells a code from a true value that is rare and far off.
/// </remarks>
internal sealed class UnknownCodeScan
{
    internal const double FarOff = 3;
    internal const long LeastRows = 3;

    // Two values that may be codes, and the one next to them.
    private const int Held = 3;
    private const int SpellingsHeld = 8;

    private sealed class End(int direction)
    {
        // The values at this end, the outermost first. One that is pushed out can never come back: the others only move outward.
        public readonly List<Entry> Values = new(Held + 1);

        public void Add(double value, string cell)
        {
            var at = 0;
            while (at < Values.Count && Values[at].Value.CompareTo(value) * direction > 0)
                at++;
            if (at < Values.Count && Values[at].Value == value)
            {
                Values[at].Count++;
                if (Values[at].Spellings.Count < SpellingsHeld && !Values[at].Spellings.Contains(cell))
                    Values[at].Spellings.Add(cell);
                return;
            }

            if (at >= Held)
                return;
            Values.Insert(at, new Entry(value, cell));
            if (Values.Count > Held)
                Values.RemoveAt(Held);
        }
    }

    private sealed class Entry(double value, string cell)
    {
        public double Value { get; } = value;
        public long Count { get; set; } = 1;
        public List<string> Spellings { get; } = [cell];
    }

    private readonly End _high = new(1);
    private readonly End _low = new(-1);
    private long _numbers;

    /// <summary>Reads one cell; one that is not a number says nothing.</summary>
    public void Add(string? cell)
    {
        if (string.IsNullOrWhiteSpace(cell)
            || !double.TryParse(cell, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value))
        {
            return;
        }

        _numbers++;
        _high.Add(value, cell);
        _low.Add(value, cell);
    }

    /// <summary>The candidates, the lowest first; empty for a column that has none.</summary>
    public List<UnknownCodeCandidate> Candidates() =>
        [.. At(_low, _high).Concat(At(_high, _low)).OrderBy(code => code.Value)];

    private IEnumerable<UnknownCodeCandidate> At(End end, End other)
    {
        // Two codes first (98 "does not know", 99 "no answer"): of the two alone, only the last could look far off.
        for (var codes = Held - 1; codes > 0; codes--)
        {
            if (end.Values.Count <= codes)
                continue;

            var found = end.Values.Take(codes).ToList();
            var next = end.Values[codes].Value;
            var range = Math.Abs(next - other.Values[0].Value);

            // No range: every other row holds one value, and a column of two or three values has no scale to be far from.
            if (range > 0 && found.Sum(code => code.Count) * 2 < _numbers && (FarOffAndShared(found, next, range) || Spelled(found, next, range)))
                return found.Select(code => new UnknownCodeCandidate { Value = code.Value, Count = code.Count, Spellings = code.Spellings });
        }

        return [];
    }

    private static bool FarOffAndShared(List<Entry> found, double next, double range) =>
        Math.Abs(found[^1].Value - next) > (found.All(code => IsAll('9', code.Value)) ? 1 : FarOff) * range
        && found.Any(code => code.Count >= LeastRows);

    private static bool Spelled(List<Entry> found, double next, double range) =>
        found.All(code => IsAll('9', code.Value) || IsAll('7', code.Value))
        && Digits(found[0].Value).Length == Digits(found[^1].Value).Length
        // Beyond the others counted from zero: the 7 that is the least of 7, 12 and 14 is a true value.
        && found.All(code => Math.Abs(code.Value) > Math.Abs(next))
        && Math.Abs(found[^1].Value - next) >= 2
        && Math.Abs(found[0].Value - next) >= range;

    private static bool IsAll(char digit, double value) => Digits(value).All(d => d == digit);

    private static string Digits(double value) => Math.Abs(value).ToString("R", CultureInfo.InvariantCulture);
}
