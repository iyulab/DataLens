using System.Text;
using CsvHelper;
using DataLens.Models;
using FilePrepper.Utils;
using UInsight;

namespace DataLens.Analyzers;

/// <summary>
/// Profiles a plain CSV file by handing the path to the engine, which reads it itself — the file is
/// neither loaded into a <c>DataFrame</c> nor written back out as one CSV string. The loader stays
/// the authority for everything it knows (encodings, delimiters, other formats, quoting in the header):
/// whenever the file is not plainly a comma-separated UTF-8 text this answers <c>null</c>, and so does
/// an engine refusal, and the caller profiles through the loader as before.
/// </summary>
internal static class FileProfiler
{
    private const int HeaderLimitBytes = 1 << 20;

    // A header carrying one of these is read by the loader with its own delimiter detection.
    private static readonly char[] OtherDelimiters = [';', '\t', '|', '"'];

    public static ProfileReport? TryProfile(string filePath)
    {
        if (!string.Equals(Path.GetExtension(filePath), ".csv", StringComparison.OrdinalIgnoreCase))
            return null;

        try
        {
            var header = ReadPlainHeader(filePath);
            if (header is null || !IsUtf8(filePath) || HasBlankLineBeforeTheLastRow(filePath))
                return null;

            using var client = new InsightClient();
            var profile = client.ProfileCsvFile(filePath);
            if (profile.Columns.Length != header.Count)
                return null;

            return ProfilingAnalyzer.BuildReport(profile, header, checked((int)profile.RowCount), header.Count, scans => ReadCells(filePath, scans));
        }
        catch (InsightException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static void ReadCells(string filePath, IReadOnlyDictionary<int, UnknownCodeScan> scans)
    {
        using var reader = new StreamReader(filePath, Encoding.UTF8);
        using var csv = CsvReader.Create(reader, CsvUtils.ReaderOptions());
        while (csv.Read())
        {
            foreach (var (index, scan) in scans)
            {
                if (index < csv.FieldCount)
                    scan.Add(csv.GetString(index));
            }
        }
    }

    /// <summary>The header's column names, or <c>null</c> when it is not a plain comma-separated line
    /// (byte-order mark, quotes, another delimiter, blank or padded or repeated names, text not in its whole form).</summary>
    private static List<string>? ReadPlainHeader(string filePath)
    {
        using var stream = File.OpenRead(filePath);
        var buffer = new byte[(int)Math.Min(HeaderLimitBytes, stream.Length)];
        var read = stream.Read(buffer, 0, buffer.Length);

        if (read >= 3 && buffer[0] == 0xEF && buffer[1] == 0xBB && buffer[2] == 0xBF)
            return null;

        var end = Array.IndexOf(buffer, (byte)'\n', 0, read);
        if (end < 0)
            return null;

        var line = Encoding.UTF8.GetString(buffer, 0, end).TrimEnd('\r');
        if (line.Length == 0 || line.IndexOfAny(OtherDelimiters) >= 0)
            return null;

        // The loader names a column in the whole form of a Korean syllable (NFC) however the file wrote it; the engine reads the bytes
        // it is given. A header written as letters (NFD) goes the loader's way, so both routes name the column alike.
        if (!line.IsNormalized(NormalizationForm.FormC))
            return null;

        var names = line.Split(',').ToList();
        if (names.Any(n => n.Length == 0 || n != n.Trim()) || names.Distinct().Count() != names.Count)
            return null;

        return names;
    }

    /// <summary>Whether an empty line is followed by more rows. The loader skips an empty line and the engine counts one in
    /// the middle of the rows as a row of missing values, so such a file goes the loader's way and both routes give the same
    /// report; empty lines after the last row are skipped by both.</summary>
    private static bool HasBlankLineBeforeTheLastRow(string filePath)
    {
        var buffer = new byte[1 << 16];
        var afterLineEnd = false;
        var sawBlank = false;
        using var stream = File.OpenRead(filePath);
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            for (var i = 0; i < read; i++)
            {
                var b = buffer[i];
                if (b == (byte)'\n')
                {
                    sawBlank |= afterLineEnd;
                    afterLineEnd = true;
                }
                else if (b != (byte)'\r')
                {
                    if (sawBlank)
                        return true;
                    afterLineEnd = false;
                }
            }
        }

        return false;
    }

    /// <summary>Whether the whole file is valid UTF-8 — the engine reads bytes as UTF-8, while the
    /// loader would have detected and converted another encoding.</summary>
    private static bool IsUtf8(string filePath)
    {
        var decoder = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetDecoder();
        var buffer = new byte[1 << 20];
        try
        {
            using var stream = File.OpenRead(filePath);
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                decoder.GetCharCount(buffer, 0, read, flush: false);
            decoder.GetCharCount(buffer, 0, 0, flush: true);
            return true;
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
    }
}
