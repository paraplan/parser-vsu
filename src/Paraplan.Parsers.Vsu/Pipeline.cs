using System.Diagnostics;
using System.Globalization;
using ExcelDataReader.Exceptions;
using Paraplan.Parsers.Vsu.Discovery;
using Paraplan.Parsers.Vsu.Fetching;
using Paraplan.Parsers.Vsu.Parsing;

namespace Paraplan.Parsers.Vsu;

/// <summary>Discovery → Fetch → Parse with console output. The result is the process exit code.</summary>
/// <param name="data">Where the archive and the manifest live.</param>
/// <param name="offline">Skip Discovery and Fetch; parse what the last run downloaded.</param>
/// <param name="output">Where to write the parsed data as JSON, if anywhere.</param>
internal sealed class Pipeline(DirectoryInfo data, bool offline, FileInfo? output)
{
    private const string UserAgent = "ParaplanParser/0.1 (+https://github.com/paraplan/parser-vsu)";

    // HttpClient.Timeout stops at response headers; the per-file timeout also covers reading the body.
    private static readonly TimeSpan PageTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan FileTimeout = TimeSpan.FromMinutes(1);

    // Single files slower than this are pointed out: usually a sign of trouble on the site or in a parser.
    private static readonly TimeSpan SlowDownload = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan SlowParse = TimeSpan.FromSeconds(1);

    private readonly List<string> _errors = [];

    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var manifest = Manifest.Load(Path.Combine(data.FullName, "manifest.json"));
        var archive = new Archive(data.FullName);

        var files = offline
            ? FromArchive(manifest, archive)
            : await FromSiteAsync(manifest, archive, cancellationToken);

        var parsed = Parse(files);

        if (output is not null)
        {
            Report.Write(output, parsed);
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
        using var http = new HttpClient { Timeout = PageTimeout };
        http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);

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
                    catch (Exception ex) when (ex is HttpRequestException ||
                                               (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
                    {
                        _errors.Add($"{file.Url}: {ex.Message}");
                        status = "Error";
                    }

                    Console.WriteLine($"  {status,-11} [{file.StudyForm,-8}] [{file.Kind,-8}] {file.Title}{Slow(fileStarted, SlowDownload)}");
                }
                Console.WriteLine();
            }
        }
        finally
        {
            // Keep what was fetched even if the run is interrupted.
            manifest.Save();
        }

        var counts = string.Join(", ", results.GroupBy(r => r.Status).Select(g => $"{g.Count()} {g.Key}"));
        Console.WriteLine(
            $"{crawl.Faculties.Count} faculties, {crawl.Files.Count} files ({counts}) " +
            $"in {Format(Stopwatch.GetElapsedTime(fetchStarted))}.");
        Console.WriteLine();

        return results.Select(r => new LocalFile(r.File, r.Path)).ToList();
    }

    private List<LocalFile> FromArchive(Manifest manifest, Archive archive)
    {
        Stage($"Reading downloaded files from {data.FullName}");

        var files = new List<LocalFile>();
        foreach (var (file, sha256) in manifest.LatestRun())
        {
            var path = archive.PathOf(sha256, Path.GetExtension(file.Url.AbsolutePath).ToLowerInvariant());
            if (File.Exists(path))
                files.Add(new LocalFile(file, path));
            else
                _errors.Add($"{file.Url}: {path} is missing from the archive.");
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

        foreach (var (file, path) in files)
        {
            var fileStarted = Stopwatch.GetTimestamp();
            var sha256 = Path.GetFileNameWithoutExtension(path); // The archive names files by their hash.
            try
            {
                switch (file.Kind)
                {
                    case ScheduleKind.Classes:
                        var timetable = TimetableSheet.Parse(Sheet.Load(path));
                        parsed.Add(new ParsedFile(file, sha256, timetable, null, Plausibility.Check(timetable), Error: null));
                        break;

                    case ScheduleKind.Credits or ScheduleKind.Exams or ScheduleKind.Defenses:
                        var schedule = AssessmentSheet.Parse(Sheet.Load(path));
                        parsed.Add(new ParsedFile(file, sha256, null, schedule, Plausibility.Check(schedule), Error: null));
                        break;
                }
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or ExcelReaderException)
            {
                // Keep the file in the report too, so a broken one is visible there and not only in the log.
                parsed.Add(new ParsedFile(file, sha256, null, null, [], ex.Message));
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

        return parsed;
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

    /// <summary>A schedule file and where its content is on disk.</summary>
    private sealed record LocalFile(ScheduleFile File, string Path);
}
