using AngleSharp.Html.Parser;

namespace Paraplan.Parsers.Vsu.Discovery;

/// <summary>Parses a faculty schedule page into links to schedule spreadsheets. No network access.</summary>
/// <remarks>The page is a Joomla article: content lives in <c>[itemprop=articleBody]</c>.</remarks>
public static class FacultyPage
{
    private const string Content = "[itemprop='articleBody']";

    private static readonly HtmlParser Html = new();
    private static readonly string[] Spreadsheets = [".xlsx", ".xls"];

    public static IReadOnlyList<ScheduleFile> Parse(Faculty faculty, string html)
    {
        var content = Html.ParseDocument(html).QuerySelector(Content)
            ?? throw new LayoutChangedException(faculty.SchedulePage, $"{Content} not found.");

        var files = new List<ScheduleFile>();
        var seen = new HashSet<Uri>();

        foreach (var link in content.QuerySelectorAll("a[href]"))
        {
            if (!Uri.TryCreate(faculty.SchedulePage, link.GetAttribute("href")?.Trim(), out var url) ||
                !IsSpreadsheet(url) ||
                !seen.Add(url))
            {
                continue;
            }

            var title = link.TextContent.Squash();
            files.Add(new ScheduleFile(faculty, title, url, KindClassifier.Classify(title)));
        }

        return files;
    }

    private static bool IsSpreadsheet(Uri url) =>
        Spreadsheets.Contains(Path.GetExtension(url.AbsolutePath), StringComparer.OrdinalIgnoreCase);
}
