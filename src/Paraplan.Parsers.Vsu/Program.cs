using Paraplan.Parsers.Vsu.Discovery;
using Paraplan.Parsers.Vsu.Fetching;

// Usage: dotnet run -- [data directory, "raw" by default]
var root = args.FirstOrDefault() ?? "raw";
var fileTimeout = TimeSpan.FromMinutes(1);

using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
http.DefaultRequestHeaders.UserAgent.ParseAdd("ParaplanParser/0.1 (+https://github.com/paraplan/parser-vsu)");

var crawl = await new Crawler(http).CrawlAsync();
var errors = crawl.Errors.Select(e => $"{e.Page}: {e.Message}").ToList();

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

foreach (var error in errors)
    Console.Error.WriteLine($"ERROR {error}");

var counts = string.Join(", ", results.GroupBy(r => r.Status).Select(g => $"{g.Count()} {g.Key}"));
Console.WriteLine($"{crawl.Faculties.Count} faculties, {crawl.Files.Count} files ({counts}), {errors.Count} errors.");

// A non-zero exit code tells CI that something is wrong with the source.
return errors.Count == 0 && crawl.Files.Count > 0 ? 0 : 1;
