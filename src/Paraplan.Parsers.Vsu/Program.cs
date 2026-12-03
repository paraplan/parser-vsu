using ExcelDataReader.Exceptions;
using Paraplan.Parsers.Vsu;
using Paraplan.Parsers.Vsu.Discovery;
using Paraplan.Parsers.Vsu.Fetching;
using Paraplan.Parsers.Vsu.Parsing;

// Usage: dotnet run -- [data directory, "raw" in the repository root by default]
Banner.Print();

var root = args.FirstOrDefault() ?? Path.Combine(RepositoryRoot(), "raw");
var fileTimeout = TimeSpan.FromMinutes(1);

using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
http.DefaultRequestHeaders.UserAgent.ParseAdd("ParaplanParser/0.1 (+https://github.com/paraplan/parser-vsu)");

// 1. Discovery
Stage("Discovering schedules on vsu.by");
var crawl = await new Crawler(http).CrawlAsync(step => Console.WriteLine(step switch
{
    { Error: { } error } => $"  {step.Faculty?.Name ?? "Faculty list"}: failed — {error}",
    { Faculty: { } faculty } => $"  {faculty.Name}: {step.Found} files",
    _ => $"  Faculty list: {step.Found} faculties",
}));
var errors = crawl.Errors.Select(e => $"{e.Page}: {e.Message}").ToList();
Console.WriteLine();

// 2. Fetch
Stage("Fetching files");
var manifest = Manifest.Load(Path.Combine(root, "manifest.json"));
var fetcher = new Fetcher(http, new Archive(root), manifest);
var results = new List<FetchResult>();

try
{
    foreach (var faculty in crawl.Faculties)
    {
        Console.WriteLine(faculty.Name);
        foreach (var file in crawl.Files.Where(f => f.Faculty == faculty))
        {
            string status;
            try
            {
                // HttpClient.Timeout stops at response headers; this one also covers reading the body.
                using var timeout = new CancellationTokenSource(fileTimeout);
                var result = await fetcher.FetchAsync(file, timeout.Token);
                results.Add(result);
                status = result.Status.ToString();
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
            {
                errors.Add($"{file.Url}: {ex.Message}");
                status = "Error";
            }

            Console.WriteLine($"  {status,-11} [{file.StudyForm,-8}] [{file.Kind,-8}] {file.Title}");
        }
        Console.WriteLine();
    }
}
finally
{
    // Keep what was fetched even if the run is interrupted.
    manifest.Save();
}

// 3. Parse
Stage("Parsing");
var timetables = 0;
var lessons = 0;
var assessmentSchedules = 0;
var assessments = 0;

foreach (var result in results)
{
    try
    {
        switch (result.File.Kind)
        {
            case ScheduleKind.Classes:
                var timetable = TimetableSheet.Parse(Sheet.Load(result.Path));
                Report(result, Plausibility.Check(timetable));
                lessons += timetable.Lessons.Count;
                timetables++;
                break;

            case ScheduleKind.Credits or ScheduleKind.Exams or ScheduleKind.Defenses:
                var schedule = AssessmentSheet.Parse(Sheet.Load(result.Path));
                Report(result, Plausibility.Check(schedule));
                assessments += schedule.Assessments.Count;
                assessmentSchedules++;
                break;
        }
    }
    catch (Exception ex) when (ex is InvalidDataException or IOException or ExcelReaderException)
    {
        errors.Add($"{result.File.Url}: {ex.Message}");
    }
}

// Parsed but implausible data is an error too: most likely the layout changed in a way the parser did not notice.
void Report(FetchResult result, IReadOnlyList<string> problems) =>
    errors.AddRange(problems.Select(problem => $"{result.File.Url}: implausible data: {problem}"));

foreach (var error in errors)
    Console.Error.WriteLine($"ERROR {error}");

var counts = string.Join(", ", results.GroupBy(r => r.Status).Select(g => $"{g.Count()} {g.Key}"));
Console.WriteLine($"{crawl.Faculties.Count} faculties, {crawl.Files.Count} files ({counts}).");
Console.WriteLine($"{timetables} class schedules ({lessons} lessons), {assessmentSchedules} credit, exam and defense schedules ({assessments} entries).");
Console.WriteLine($"{errors.Count} errors.");

// A non-zero exit code tells CI that something is wrong with the source.
return errors.Count == 0 && crawl.Files.Count > 0 ? 0 : 1;

static void Stage(string title)
{
    Console.ForegroundColor = ConsoleColor.Cyan;
    Console.WriteLine($"▸ {title}");
    Console.ResetColor();
}

// The directory with the .slnx file, so Rider and `dotnet run` share one raw/ no matter where they start.
static string RepositoryRoot()
{
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
    {
        if (dir.EnumerateFiles("*.slnx").Any())
            return dir.FullName;
    }

    return Environment.CurrentDirectory;
}
