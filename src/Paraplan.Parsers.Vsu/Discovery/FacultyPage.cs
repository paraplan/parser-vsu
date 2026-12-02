using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace Paraplan.Parsers.Vsu.Discovery;

/// <summary>Parses a faculty schedule page into links to schedule spreadsheets. No network access.</summary>
/// <remarks>
/// The page is a Joomla article: content lives in <c>[itemprop=articleBody]</c> and holds a table with
/// two columns, «Дневная форма получения образования» (full-time) and «Заочная форма получения образования» (part-time).
/// The study form is taken from the column the link is in.
/// </remarks>
public static class FacultyPage
{
    private const string Content = "[itemprop='articleBody']";
    private const string StudyFormHeader = "форма получения образования";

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
            files.Add(new ScheduleFile(faculty, title, url, StudyFormOf(link), KindClassifier.Classify(title)));
        }

        return files;
    }

    private static bool IsSpreadsheet(Uri url) =>
        Spreadsheets.Contains(Path.GetExtension(url.AbsolutePath), StringComparer.OrdinalIgnoreCase);

    private static StudyForm StudyFormOf(IElement link)
    {
        var cell = link.Closest("td, th");
        var table = cell?.Closest("table");
        if (cell?.ParentElement is not { } row || table is null)
            return StudyForm.Unknown;

        var header = table.QuerySelectorAll("tr")
            .FirstOrDefault(r => r.TextContent.Contains(StudyFormHeader, StringComparison.OrdinalIgnoreCase));
        if (header is null)
            return StudyForm.Unknown;

        var column = Cells(row).IndexOf(cell);
        var captions = Cells(header);
        if (column < 0 || column >= captions.Count)
            return StudyForm.Unknown;

        var caption = captions[column].TextContent;
        if (caption.Contains("дневн", StringComparison.OrdinalIgnoreCase))
            return StudyForm.FullTime;
        if (caption.Contains("заочн", StringComparison.OrdinalIgnoreCase))
            return StudyForm.PartTime;

        return StudyForm.Unknown;
    }

    private static List<IElement> Cells(IElement row) =>
        row.Children.Where(e => e.LocalName is "td" or "th").ToList();
}
