using System.Text;
using System.Text.RegularExpressions;

namespace PrRadar.Core.Scoring;

/// <summary>
/// A file path pattern, matched case-insensitively against repository-relative paths such as <c>src/App/Program.cs</c>.
/// <list type="bullet">
/// <item><c>*</c> matches any characters except <c>/</c>; <c>?</c> matches one character except <c>/</c>.</item>
/// <item><c>**</c> as a whole segment matches any number of folders, including none.</item>
/// <item>A pattern without <c>/</c>, such as <c>*.csproj</c>, matches the file name in any folder.</item>
/// <item>A pattern ending in <c>/</c>, such as <c>Migrations/</c>, matches everything inside that folder, at any depth.</item>
/// <item>Any other pattern matches from the repository root; a leading <c>/</c> is ignored.</item>
/// </list>
/// </summary>
public sealed class GlobPattern
{
    private readonly Regex regex;

    public GlobPattern(string pattern)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pattern);
        Pattern = pattern;
        regex = new Regex(
            ToRegex(Normalize(pattern)),
            // NonBacktracking keeps matching linear-time, so a user-supplied pattern cannot hang the scorer.
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    }

    /// <summary>The pattern as the user wrote it.</summary>
    public string Pattern { get; }

    public bool IsMatch(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return regex.IsMatch(path.Replace('\\', '/').TrimStart('/'));
    }

    public override string ToString() => Pattern;

    private static string Normalize(string pattern)
    {
        var normalized = pattern.Trim().Replace('\\', '/');

        if (normalized.EndsWith('/'))
        {
            // "Migrations/" means that folder wherever it is, unless it is anchored with a leading "/".
            normalized = (normalized.StartsWith('/') ? normalized : "**/" + normalized) + "**";
        }
        else if (!normalized.Contains('/'))
        {
            normalized = "**/" + normalized;
        }

        return normalized.TrimStart('/');
    }

    private static string ToRegex(string glob)
    {
        var builder = new StringBuilder("^");
        var i = 0;
        while (i < glob.Length)
        {
            var c = glob[i];
            var isDoubleStar = c == '*' && i + 1 < glob.Length && glob[i + 1] == '*';
            var startsSegment = i == 0 || glob[i - 1] == '/';

            if (isDoubleStar && startsSegment && i + 2 < glob.Length && glob[i + 2] == '/')
            {
                builder.Append("(?:[^/]*/)*"); // "**/": zero or more folders
                i += 3;
            }
            else if (isDoubleStar && startsSegment && i + 2 == glob.Length)
            {
                builder.Append(".*"); // trailing "**": everything below
                i += 2;
            }
            else if (isDoubleStar)
            {
                builder.Append("[^/]*"); // "**" inside a name behaves like "*"
                i += 2;
            }
            else if (c == '*')
            {
                builder.Append("[^/]*");
                i++;
            }
            else if (c == '?')
            {
                builder.Append("[^/]");
                i++;
            }
            else
            {
                builder.Append(Regex.Escape(c.ToString()));
                i++;
            }
        }

        return builder.Append('$').ToString();
    }
}
