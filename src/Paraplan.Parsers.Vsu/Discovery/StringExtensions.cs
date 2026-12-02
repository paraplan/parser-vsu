using System.Text.RegularExpressions;

namespace Paraplan.Parsers.Vsu.Discovery;

internal static partial class StringExtensions
{
    /// <summary>Collapses all whitespace (including &amp;nbsp; and line breaks) into single spaces and trims.</summary>
    public static string Squash(this string text) => Whitespace().Replace(text, " ").Trim();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
