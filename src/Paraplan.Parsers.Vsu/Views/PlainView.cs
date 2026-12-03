using Paraplan.Parsers.Vsu.Discovery;
using Paraplan.Parsers.Vsu.Merging;

namespace Paraplan.Parsers.Vsu.Views;

/// <summary>
/// Plain lines, one per event, for logs: CI, pipes, anything that is not a terminal. Nothing is redrawn.
/// </summary>
/// <remarks>
/// Errors go to stderr as «ERROR …»: the Source check collects them into its issue by that prefix.
/// In GitHub Actions errors and ambiguous decisions are also written as workflow commands,
/// so they show up as annotations on the run.
/// </remarks>
internal sealed class PlainView : IView
{
    private static readonly bool GitHubActions = Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true";

    public void Start()
    {
        Console.WriteLine($"Paraplan · Vitebsk State University schedule parser · v{Banner.Version}");
        Console.WriteLine();
    }

    public Task<T> StageAsync<T>(string title, int? total, Func<IStageProgress, Task<T>> work)
    {
        Console.WriteLine($"▸ {title}");
        return work(Silent.Instance);
    }

    public void Retry(string message) => Console.WriteLine($"  retry: {message}");

    public void Discovered(CrawlResult crawl, TimeSpan elapsed)
    {
        foreach (var faculty in crawl.Faculties)
            Console.WriteLine($"  {faculty.Name}: {crawl.Files.Count(f => f.Faculty == faculty)} files");
        foreach (var error in crawl.Errors)
            Console.WriteLine($"  {error.Page}: failed — {error.Message}");
        Console.WriteLine($"  {crawl.Faculties.Count} schedule pages, {crawl.Files.Count} files in {Show.Elapsed(elapsed)}");
        Console.WriteLine();
    }

    public void Fetched(IReadOnlyList<Faculty> pages, IReadOnlyList<FetchedFile> files, TimeSpan elapsed)
    {
        foreach (var page in pages)
        {
            Console.WriteLine($"  {page.Name}");
            foreach (var (file, outcome, took) in files.Where(f => f.File.Faculty == page))
            {
                var slow = took > Show.SlowDownload ? $"  (slow: {Show.Elapsed(took)})" : "";
                Console.WriteLine($"    {outcome,-9} [{file.Kind,-8}] {file.Title}{slow}");
            }
        }

        var counts = files.GroupBy(f => f.Outcome).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key}");
        Console.WriteLine($"  {files.Count} files ({string.Join(", ", counts)}) in {Show.Elapsed(elapsed)}");
        Console.WriteLine();
    }

    public void ReadArchive(DirectoryInfo data, int files)
    {
        Console.WriteLine("▸ Reading downloaded files");
        Console.WriteLine($"  {files} files from the last run in {data.FullName}");
        Console.WriteLine();
    }

    public void Parsed(IReadOnlyList<ParsedFile> files, IReadOnlyList<SlowFile> slow, TimeSpan elapsed)
    {
        foreach (var (file, took) in slow)
            Console.WriteLine($"  {file.Faculty.Name}: {file.Title}  (slow: {Show.Elapsed(took)})");
        Console.WriteLine($"  {Show.Parsed(files)} in {Show.Elapsed(elapsed)}");
        Console.WriteLine();
    }

    public void Merged(MergedSchedule merged, DateOnly? from, TimeSpan elapsed)
    {
        foreach (var decision in merged.Decisions)
        {
            Console.WriteLine($"  {decision}");
            if (decision.IsAmbiguous && GitHubActions)
                Console.WriteLine($"::warning title=Ambiguous merge::{Escape(decision.Text)}");
        }

        Console.WriteLine($"  {Show.Merged(merged)}, {Show.Range(from)}, in {Show.Elapsed(elapsed)}");
        Console.WriteLine();
    }

    public void Written(FileInfo output) => Console.WriteLine($"Parsed data written to {output.FullName}.");

    public void Finished(IReadOnlyList<string> errors, TimeSpan elapsed)
    {
        foreach (var error in errors)
        {
            Console.Error.WriteLine($"ERROR {error}");
            if (GitHubActions)
                Console.WriteLine($"::error::{Escape(error)}");
        }

        Console.WriteLine($"{errors.Count} errors · total {Show.Elapsed(elapsed)}.");
    }

    /// <summary>Workflow commands end at a line break and treat «%» specially.</summary>
    private static string Escape(string text) =>
        text.Replace("%", "%25").Replace("\r", "%0D").Replace("\n", "%0A");

    private sealed class Silent : IStageProgress
    {
        public static readonly Silent Instance = new();

        public void Advance(string? item = null)
        {
        }
    }
}
