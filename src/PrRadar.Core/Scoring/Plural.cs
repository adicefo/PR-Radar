using System.Globalization;

namespace PrRadar.Core.Scoring;

/// <summary>Formats counts for reason strings: "1 file", "1,240 files".</summary>
internal static class Plural
{
    public static string Of(int count, string singular, string? plural = null) =>
        string.Create(CultureInfo.InvariantCulture, $"{count:N0} {(count == 1 ? singular : plural ?? singular + "s")}");

    /// <summary>Joins up to <paramref name="max"/> names and says how many more there are.</summary>
    public static string List(IReadOnlyCollection<string> names, int max = 3)
    {
        var shown = string.Join(", ", names.Take(max));
        var rest = names.Count - max;
        return rest > 0 ? $"{shown} and {rest} more" : shown;
    }
}
