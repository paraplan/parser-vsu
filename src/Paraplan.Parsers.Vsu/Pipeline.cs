using System.Diagnostics;
using System.Globalization;
using ExcelDataReader.Exceptions;
using Paraplan.Parsers.Vsu.Discovery;
using Paraplan.Parsers.Vsu.Fetching;
using Paraplan.Parsers.Vsu.Merging;
using Paraplan.Parsers.Vsu.Parsing;
using Polly.Timeout;

namespace Paraplan.Parsers.Vsu;

/// <summary>Discovery → Fetch → Parse → Merge with console output. The result is the process exit code.</summary>
/// <param name="data">Where the archive and the manifest live.</param>
/// <param name="offline">Skip Discovery and Fetch; parse what the last run downloaded.</param>
/// <param name="includePast">Keep the past; by default the output starts yesterday.</param>
/// <param name="output">Where to write the parsed data as JSON, if anywhere.</param>
internal sealed class Pipeline(DirectoryInfo data, bool offline, bool includePast, FileInfo? output)
{
    // The client's own timeout stops at response headers; this one also covers reading the body, retries included.
    private static readonly TimeSpan FileTimeout = TimeSpan.FromMinutes(3);

    // Single files slower than this are pointed out: usually a sign of trouble on the site or in a parser.
    private static readonly TimeSpan SlowDownload = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan SlowParse = TimeSpan.FromSeconds(1);

    private readonly List<string> _errors = [];

    /// <summary>
    /// Where the output starts by default. A day of margin instead of a time zone: wherever the parser runs,
    /// today in Vitebsk is never cut off.
    /// </summary>
    private static DateOnly Yesterday() => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);

    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var manifest = Manifest.Load(Path.Combine(data.FullName, "manifest.json"));
        var archive = new Archive(data.FullName);

        var files = offline
            ? FromArchive(manifest, archive)
            : await FromSiteAsync(manifest, archive, cancellationToken);

        var parsed = Parse(files);
        var from = includePast ? (DateOnly?)null : Yesterday();
        var merged = Merge(parsed, from);

        if (output is not null)
        {
            Report.Write(output, parsed, merged, from);
            Console.WriteLine($"Parsed data written to {output.FullName}.");
        }

        foreach (var error in _errors)
            Console.Error.WriteLine($"ERROR {error}");

        Console.WriteLine($"{_errors.Count} errors · total {Format(Stopwatch.GetElapsedTime(started))}.");

        // A non-zero exit code tells CI that something is wrong with the source.
        return _errors.Count == 0 && files.Count > 0 ? 0 : 1;
    }

    private async Task<List<LocalFile>> FromSiteAsync(Manifest manifest, Archive archive, CancellationToken cancellationToken)
    {
        using var http = Http.Create(onRetry: message => Console.WriteLine($"  retry: {message}"));

        Stage("Discovering schedules on vsu.by");
        var discoveryStarted = Stopwatch.GetTimestamp();
        var crawl = await new Crawler(http).CrawlAsync(step => Console.WriteLine(step switch
        {
            { Error: { } error } => $"  {step.Faculty?.Name ?? "Faculty list"}: failed — {error}",
            { Faculty: { } faculty } => $"  {faculty.Name}: {step.Found} files",
            _ => $"  Faculty list: {step.Found} faculties",
        }), cancellationToken);
        _errors.AddRange(crawl.Errors.Select(e => $"{e.Page}: {e.Message}"));
        Console.WriteLine($"  done in {Format(Stopwatch.GetElapsedTime(discoveryStarted))}");
        Console.WriteLine();

        Stage("Fetching files");
        var fetchStarted = Stopwatch.GetTimestamp();
        var fetcher = new Fetcher(http, archive, manifest);
        var results = new List<FetchResult>();
        var fallbacks = new List<LocalFile>();

        try
        {
            foreach (var faculty in crawl.Faculties)
            {
                Console.WriteLine(faculty.Name);
                foreach (var file in crawl.Files.Where(f => f.Faculty == faculty))
                {
                    string status;
                    var fileStarted = Stopwatch.GetTimestamp();
                    try
                    {
                        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                        timeout.CancelAfter(FileTimeout);
                        var result = await fetcher.FetchAsync(file, timeout.Token);
                        results.Add(result);
                        status = result.Status.ToString();
                    }
                    catch (Exception ex) when (ex is HttpRequestException or TimeoutRejectedException ||
                                               (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
                    {
                        _errors.Add($"{file.Url}: {ex.Message}");

                        // Without the file, a weekly change would silently lose to the monthly schedule:
                        // the version from the last run is better than nothing, and the merge says it is used.
                        if (Archived(manifest, archive, file) is { } path)
                        {
                            manifest.Touch(file, DateTimeOffset.UtcNow); // Still linked on the site.
                            fallbacks.Add(new LocalFile(file, path, manifest.Find(file.Url)!.Published, ex.Message));
                            status = "Error, kept";
                        }
                        else
                        {
                            status = "Error";
                        }
                    }

                    Console.WriteLine($"  {status,-11} [{file.Kind,-8}] {file.Title}{Slow(fileStarted, SlowDownload)}");
                }
                Console.WriteLine();
            }
        }
        finally
        {
            // Keep what was fetched even if the run is interrupted.
            manifest.Save();
        }

        var statuses = results.GroupBy(r => r.Status).Select(g => $"{g.Count()} {g.Key}").ToList();
        if (fallbacks.Count > 0)
            statuses.Add($"{fallbacks.Count} failed, kept from the archive");
        var counts = string.Join(", ", statuses);
        Console.WriteLine(
            $"{crawl.Faculties.Count} schedule pages, {crawl.Files.Count} files ({counts}) " +
            $"in {Format(Stopwatch.GetElapsedTime(fetchStarted))}.");
        Console.WriteLine();

        return results
            .Select(r => new LocalFile(r.File, r.Path, manifest.Find(r.File.Url)?.Published ?? DateTimeOffset.UtcNow))
            .Concat(fallbacks)
            .ToList();
    }

    /// <summary>Where the archive keeps the last downloaded version of <paramref name="file"/>; null when it has none.</summary>
    private static string? Archived(Manifest manifest, Archive archive, ScheduleFile file)
    {
        if (manifest.Find(file.Url)?.Latest is not { } sha256)
            return null;

        var path = archive.PathOf(sha256, Path.GetExtension(file.Url.AbsolutePath).ToLowerInvariant());
        return File.Exists(path) ? path : null;
    }

    private List<LocalFile> FromArchive(Manifest manifest, Archive archive)
    {
        Stage($"Reading downloaded files from {data.FullName}");

        var files = new List<LocalFile>();
        foreach (var (file, sha256, published) in manifest.LatestRun())
        {
            if (Archived(manifest, archive, file) is { } path)
                files.Add(new LocalFile(file, path, published));
            else
                _errors.Add($"{file.Url}: version {sha256} is missing from the archive.");
        }

        if (files.Count == 0)
            _errors.Add("Nothing downloaded yet: run once without --offline.");

        Console.WriteLine($"{files.Count} files from the last run.");
        Console.WriteLine();
        return files;
    }

    private List<ParsedFile> Parse(IReadOnlyList<LocalFile> files)
    {
        Stage("Parsing");
        var parseStarted = Stopwatch.GetTimestamp();
        var parsed = new List<ParsedFile>();

        foreach (var (file, path, published, fetchError) in files)
        {
            // The academic calendar is a big sheet and certainly not a schedule: not worth loading.
            if (file.Kind == ScheduleKind.Calendar)
                continue;

            var fileStarted = Stopwatch.GetTimestamp();
            var sha256 = Path.GetFileNameWithoutExtension(path); // The archive names files by their hash.
            try
            {
                // The parser is chosen by the file's layout, not by the link text.
                var sheet = Sheet.Load(path);
                switch (Layouts.Detect(sheet))
                {
                    case Layout.Classes:
                        var timetable = TimetableSheet.Parse(sheet);
                        parsed.Add(new ParsedFile(file, sha256, published, timetable, null, Plausibility.Check(timetable), null, fetchError));
                        break;

                    case Layout.Session:
                        var schedule = AssessmentSheet.Parse(sheet);
                        parsed.Add(new ParsedFile(file, sha256, published, null, schedule, Plausibility.Check(schedule), null, fetchError));
                        break;

                    // A link that does not say what it is («Подгруппы по кандидатскому») and is not a schedule: fine.
                    case Layout.Unknown when file.Kind == ScheduleKind.Unknown:
                        break;

                    // A link that promises a schedule, but the file is not one we know: most likely the layout changed.
                    default:
                        throw new InvalidDataException(
                            $"Unexpected layout: the link says {file.Kind}, but the file is neither a class schedule nor a session schedule.");
                }
            }
            catch (Exception ex)
            {
                // One broken file must not stop the others: anything a parser throws is this file's error.
                // Keep the file in the report too, so a broken one is visible there and not only in the log.
                var error = ex is InvalidDataException or IOException or ExcelReaderException
                    ? ex.Message
                    : $"{ex.GetType().Name}: {ex.Message}"; // Unexpected: most likely a parser bug, worth the type.
                parsed.Add(new ParsedFile(file, sha256, published, null, null, [], error, fetchError));
            }

            if (Slow(fileStarted, SlowParse) is { Length: > 0 } slow)
                Console.WriteLine($"  {file.Faculty.Name}: {file.Title}{slow}");
        }

        _errors.AddRange(parsed.Where(p => p.Error is not null).Select(p => $"{p.File.Url}: {p.Error}"));

        // Parsed but implausible data is an error too: most likely the layout changed in a way the parser did not notice.
        _errors.AddRange(parsed.SelectMany(p => p.Problems.Select(problem => $"{p.File.Url}: implausible data: {problem}")));

        var timetables = parsed.Where(p => p.Timetable is not null).ToList();
        var assessments = parsed.Where(p => p.Assessments is not null).ToList();
        Console.WriteLine(
            $"{timetables.Count} class schedules ({timetables.Sum(p => p.Timetable!.Lessons.Count)} lessons), " +
            $"{assessments.Count} credit, exam and defense schedules ({assessments.Sum(p => p.Assessments!.Assessments.Count)} entries) " +
            $"in {Format(Stopwatch.GetElapsedTime(parseStarted))}.");
        Console.WriteLine();

        return parsed;
    }

    private static MergedSchedule Merge(IReadOnlyList<ParsedFile> parsed, DateOnly? from)
    {
        Stage(from is { } start
            ? string.Create(CultureInfo.InvariantCulture, $"Merging files, from {start:yyyy-MM-dd} on")
            : "Merging files, past included");
        var started = Stopwatch.GetTimestamp();

        var merged = Merger.Merge(parsed.Where(p => p.Error is null).ToList(), from);

        foreach (var decision in merged.Decisions)
        {
            var ambiguous = decision.Contains("AMBIGUOUS", StringComparison.Ordinal);
            if (ambiguous)
                Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine($"  {decision}");
            Console.ResetColor();
        }

        Console.WriteLine(
            $"{merged.Groups.Count} groups, {merged.Days.Count} group days, {merged.Sessions.Count} session entries " +
            $"in {Format(Stopwatch.GetElapsedTime(started))}.");
        Console.WriteLine();
        return merged;
    }

    /// <summary>« (slow: 3.4 s)» when the operation that started at <paramref name="started"/> took too long, otherwise empty.</summary>
    private static string Slow(long started, TimeSpan threshold) =>
        Stopwatch.GetElapsedTime(started) is var elapsed && elapsed > threshold ? $"  (slow: {Format(elapsed)})" : "";

    /// <summary>«850 ms» or «3.8 s».</summary>
    private static string Format(TimeSpan elapsed) =>
        elapsed.TotalSeconds < 1
            ? string.Create(CultureInfo.InvariantCulture, $"{elapsed.TotalMilliseconds:0} ms")
            : string.Create(CultureInfo.InvariantCulture, $"{elapsed.TotalSeconds:0.0} s");

    private static void Stage(string title)
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine($"▸ {title}");
        Console.ResetColor();
    }

    /// <summary>A schedule file, where its content is on disk and when that version appeared on the site.</summary>
    /// <param name="FetchError">Why this run could not download it, when the archived version stands in.</param>
    private sealed record LocalFile(ScheduleFile File, string Path, DateTimeOffset Published, string? FetchError = null);
}
