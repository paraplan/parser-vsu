namespace Paraplan.Parsers.Vsu.Discovery;

/// <summary>Finds faculties on the site and collects links to their schedule files.</summary>
/// <remarks>
/// Pages are requested one at a time: there are only a few, and the university site should not be overloaded.
/// An error on one page does not stop the others; it ends up in <see cref="CrawlResult.Errors"/>.
/// </remarks>
public sealed class Crawler(HttpClient http)
{
    public async Task<CrawlResult> CrawlAsync(CancellationToken cancellationToken = default)
    {
        var errors = new List<CrawlError>();
        var faculties = await TryLoadAsync(Site.ScheduleIndex, IndexPage.Parse, errors, cancellationToken) ?? [];
        var files = new List<ScheduleFile>();

        foreach (var faculty in faculties)
        {
            var found = await TryLoadAsync(
                faculty.SchedulePage, html => FacultyPage.Parse(faculty, html), errors, cancellationToken);
            files.AddRange(found ?? []);
        }

        return new CrawlResult(faculties, files, errors);
    }

    private async Task<T?> TryLoadAsync<T>(
        Uri page, Func<string, T> parse, List<CrawlError> errors, CancellationToken cancellationToken)
        where T : class
    {
        try
        {
            return parse(await http.GetStringAsync(page, cancellationToken));
        }
        catch (Exception ex) when (ex is HttpRequestException or LayoutChangedException ||
                                   (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            errors.Add(new CrawlError(page, ex.Message));
            return null;
        }
    }
}

public sealed record CrawlResult(
    IReadOnlyList<Faculty> Faculties,
    IReadOnlyList<ScheduleFile> Files,
    IReadOnlyList<CrawlError> Errors);

public sealed record CrawlError(Uri Page, string Message);
