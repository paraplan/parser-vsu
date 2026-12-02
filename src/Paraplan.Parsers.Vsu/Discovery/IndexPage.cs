using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;

namespace Paraplan.Parsers.Vsu.Discovery;

/// <summary>Parses <see cref="Site.ScheduleIndex"/> into the list of faculties. No network access.</summary>
/// <remarks>
/// Faculty links are recognized by their URL, not by their place in the layout:
/// <c>/universitet/fakultety/{slug}/raspisanie.html</c>. Menu links such as
/// <c>/universitet/fakultety/{slug}.html</c> do not match.
/// </remarks>
public static partial class IndexPage
{
    private static readonly HtmlParser Html = new();

    public static IReadOnlyList<Faculty> Parse(string html)
    {
        var faculties = new List<Faculty>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var link in Html.ParseDocument(html).QuerySelectorAll("a[href]"))
        {
            if (!Uri.TryCreate(Site.ScheduleIndex, link.GetAttribute("href")?.Trim(), out var url) ||
                !Site.Owns(url) ||
                FacultyPath().Match(url.AbsolutePath) is not { Success: true } match)
            {
                continue;
            }

            var slug = match.Groups["slug"].Value;
            var name = link.TextContent.Squash();
            if (name.Length > 0 && seen.Add(slug))
                faculties.Add(new Faculty(slug, name));
        }

        return faculties.Count > 0
            ? faculties
            : throw new LayoutChangedException(Site.ScheduleIndex, "No faculty links found.");
    }

    [GeneratedRegex(@"^/universitet/fakultety/(?<slug>[a-z0-9-]+)/raspisanie\.html$", RegexOptions.IgnoreCase)]
    private static partial Regex FacultyPath();
}
