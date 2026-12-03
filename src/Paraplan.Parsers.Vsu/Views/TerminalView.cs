using Paraplan.Parsers.Vsu.Discovery;
using Paraplan.Parsers.Vsu.Merging;
using Spectre.Console;

namespace Paraplan.Parsers.Vsu.Views;

/// <summary>
/// For a person at a terminal: progress bars while stages run, then a short summary of each,
/// tables instead of long lists, decisions grouped by what needs a look first.
/// </summary>
internal sealed class TerminalView : IView
{
    /// <summary>Longer lists are cut: the JSON output and <see cref="PlainView"/> have everything.</summary>
    private const int ListLimit = 6;

    private readonly List<string> _retries = [];

    public void Start()
    {
        // Away from the command that started the run.
        AnsiConsole.WriteLine();
        AnsiConsole.Write(new Spectre.Console.Text(Banner.Logo + Environment.NewLine, new Style(Color.Aqua)));
        AnsiConsole.MarkupLine($"[grey]Paraplan · Vitebsk State University schedule parser · v{Markup.Escape(Banner.Version)}[/]");
        AnsiConsole.WriteLine();
    }

    public async Task<T> StageAsync<T>(string title, int? total, Func<IStageProgress, Task<T>> work)
    {
        try
        {
            return await AnsiConsole.Progress()
                .AutoClear(true)
                .Columns(
                    new SpinnerColumn(),
                    new TaskDescriptionColumn { Alignment = Justify.Left },
                    new ProgressBarColumn(),
                    new ElapsedTimeColumn())
                .StartAsync(context =>
                {
                    var task = context.AddTask(Markup.Escape(title), maxValue: Math.Max(total ?? 1, 1));
                    task.IsIndeterminate = total is null;
                    return work(new StageProgress(task, title));
                });
        }
        finally
        {
            // Written after the bar is gone: lines printed under a live progress bar get mixed up with it.
            lock (_retries)
            {
                foreach (var retry in _retries)
                    AnsiConsole.MarkupLine($"  [yellow]↻[/] [grey]{Markup.Escape(retry)}[/]");
                _retries.Clear();
            }
        }
    }

    public void Retry(string message)
    {
        lock (_retries)
            _retries.Add(message);
    }

    public void Discovered(CrawlResult crawl, TimeSpan elapsed)
    {
        Stage("Discovery", $"{crawl.Faculties.Count} schedule pages · {crawl.Files.Count} files", elapsed);
        foreach (var error in crawl.Errors)
            AnsiConsole.MarkupLine($"  [red]✗[/] {Markup.Escape(error.Page.ToString())} [grey]{Markup.Escape(error.Message)}[/]");
        AnsiConsole.WriteLine();
    }

    public void Fetched(IReadOnlyList<Faculty> pages, IReadOnlyList<FetchedFile> files, TimeSpan elapsed)
    {
        var outcomes = files.GroupBy(f => f.Outcome).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key.ToString().ToLowerInvariant()}");
        Stage("Fetch", $"{files.Count} files: {string.Join(" · ", outcomes)}", elapsed);

        var table = new Table().Border(TableBorder.Simple).BorderColor(Color.Grey)
            .AddColumn("Page")
            .AddColumn(new TableColumn("Files").RightAligned())
            .AddColumn(new TableColumn("New").RightAligned())
            .AddColumn(new TableColumn("Changed").RightAligned())
            .AddColumn(new TableColumn("Unchanged").RightAligned())
            .AddColumn(new TableColumn("Kept").RightAligned())
            .AddColumn(new TableColumn("Failed").RightAligned());

        foreach (var page in pages)
        {
            var own = files.Where(f => f.File.Faculty == page).ToList();
            string Cell(FetchOutcome outcome, string color) =>
                own.Count(f => f.Outcome == outcome) is var n and > 0 ? $"[{color}]{n}[/]" : "[grey]·[/]";

            table.AddRow(
                Markup.Escape(page.Name),
                own.Count.ToString(),
                Cell(FetchOutcome.New, "green"),
                Cell(FetchOutcome.Changed, "aqua"),
                Cell(FetchOutcome.Unchanged, "default"),
                Cell(FetchOutcome.Kept, "yellow"),
                Cell(FetchOutcome.Failed, "red"));
        }

        AnsiConsole.Write(table);

        // What is worth a look: anything but «nothing changed».
        var notable = files.Where(f => f.Outcome != FetchOutcome.Unchanged).ToList();
        ShowList(notable, f => $"{Marker(f.Outcome)} {Markup.Escape(f.File.Faculty.Name)} › {Markup.Escape(f.File.Title)}");

        foreach (var (file, _, took) in files.Where(f => f.Elapsed > Show.SlowDownload))
            AnsiConsole.MarkupLine($"  [yellow]◷[/] {Markup.Escape(file.Title)} [grey]downloaded in {Show.Elapsed(took)}[/]");

        AnsiConsole.WriteLine();
    }

    public void ReadArchive(DirectoryInfo data, int files)
    {
        AnsiConsole.MarkupLine($"[aqua]▸[/] [bold]{"Archive",-9}[/] {files} files from the last run [grey]{Markup.Escape(data.FullName)}[/]");
        AnsiConsole.WriteLine();
    }

    public void Parsed(IReadOnlyList<ParsedFile> files, IReadOnlyList<SlowFile> slow, TimeSpan elapsed)
    {
        Stage("Parse", Show.Parsed(files), elapsed);

        var failed = files.Count(f => f.Error is not null);
        if (failed > 0)
            AnsiConsole.MarkupLine($"  [red]✗[/] {failed} files could not be parsed [grey](listed at the end)[/]");

        foreach (var (file, took) in slow)
            AnsiConsole.MarkupLine($"  [yellow]◷[/] {Markup.Escape(file.Title)} [grey]parsed in {Show.Elapsed(took)}[/]");

        AnsiConsole.WriteLine();
    }

    public void Merged(MergedSchedule merged, DateOnly? from, TimeSpan elapsed)
    {
        Stage("Merge", $"{Show.Merged(merged)} · {Show.Range(from)}", elapsed);

        foreach (var (group, decisions) in Show.Grouped(merged.Decisions))
        {
            var (symbol, title, color) = Describe(group);
            AnsiConsole.MarkupLine($"  [{color}]{symbol} {title}[/] [grey]({decisions.Count})[/]");

            // Every ambiguous decision is shown: each one is a question for a person.
            var shown = group == DecisionGroup.Ambiguous ? decisions.Count : ListLimit;
            foreach (var decision in decisions.Take(shown))
                AnsiConsole.MarkupLine($"    [grey]{Markup.Escape(decision.Text)}[/]");
            if (decisions.Count > shown)
                AnsiConsole.MarkupLine($"    [grey]… and {decisions.Count - shown} more[/]");
        }

        AnsiConsole.WriteLine();
    }

    public void Written(FileInfo output) =>
        AnsiConsole.MarkupLine($"[aqua]→[/] Parsed data written to [link]{Markup.Escape(output.FullName)}[/]");

    public void Finished(IReadOnlyList<string> errors, TimeSpan elapsed)
    {
        AnsiConsole.WriteLine();

        if (errors.Count == 0)
        {
            AnsiConsole.MarkupLine($"[green]✓ Done[/] in {Show.Elapsed(elapsed)}");
            return;
        }

        AnsiConsole.MarkupLine($"[red]✗ {errors.Count} errors[/] · {Show.Elapsed(elapsed)}");
        foreach (var error in errors)
        {
            // «https://…/file.xlsx: message»: the file name is what a person recognizes.
            var (where, what) = Split(error);
            AnsiConsole.MarkupLine($"  [red]•[/] {Markup.Escape(where)}");
            if (what is not null)
                AnsiConsole.MarkupLine($"    [grey]{Markup.Escape(what)}[/]");
        }
    }

    /// <summary>«▸ Fetch     96 files: … 5.2 s».</summary>
    private static void Stage(string title, string summary, TimeSpan elapsed) =>
        AnsiConsole.MarkupLine($"[aqua]▸[/] [bold]{title,-9}[/] {Markup.Escape(summary)} [grey]{Show.Elapsed(elapsed)}[/]");

    private static void ShowList<T>(IReadOnlyList<T> items, Func<T, string> line)
    {
        foreach (var item in items.Take(ListLimit * 2))
            AnsiConsole.MarkupLine($"  {line(item)}");
        if (items.Count > ListLimit * 2)
            AnsiConsole.MarkupLine($"  [grey]… and {items.Count - ListLimit * 2} more[/]");
    }

    private static string Marker(FetchOutcome outcome) => outcome switch
    {
        FetchOutcome.New => "[green]+ new    [/]",
        FetchOutcome.Changed => "[aqua]~ changed[/]",
        FetchOutcome.Kept => "[yellow]⟲ kept   [/]",
        FetchOutcome.Failed => "[red]✗ failed [/]",
        _ => "[grey]= same   [/]",
    };

    private static (string Symbol, string Title, string Color) Describe(DecisionGroup group) => group switch
    {
        DecisionGroup.Ambiguous => ("⚠", "Ambiguous: the rules could not choose, a person should look", "yellow"),
        DecisionGroup.Archived => ("⟲", "Archived versions used for files that failed to download", "yellow"),
        DecisionGroup.Clashes => ("⚡", "Session entries clashing with classes", "default"),
        DecisionGroup.Rescheduled => ("↻", "Moved by newer session schedules", "aqua"),
        DecisionGroup.Foreign => ("◐", "Foreign students given groups of their own", "default"),
        DecisionGroup.Chosen => ("▶", "Days taken from one file over another", "default"),
        DecisionGroup.Identical => ("=", "Identical files", "grey"),
        _ => ("·", "Bookkeeping", "grey"),
    };

    private static (string Where, string? What) Split(string error)
    {
        // The URL has «https:» in it, so the first colon followed by a space ends it.
        var at = error.IndexOf(": ", StringComparison.Ordinal);
        if (at < 0)
            return (error, null);

        var where = error[..at];
        if (Uri.TryCreate(where, UriKind.Absolute, out var url))
            where = Uri.UnescapeDataString(Path.GetFileName(url.AbsolutePath)) is { Length: > 0 } name ? name : url.ToString();

        return (where, error[(at + 2)..]);
    }

    private sealed class StageProgress(ProgressTask task, string title) : IStageProgress
    {
        private int _done;

        public void Advance(string? item = null)
        {
            var done = Interlocked.Increment(ref _done);
            if (!task.IsIndeterminate)
                task.Increment(1);

            var count = task.IsIndeterminate ? $"{done}" : $"{done}/{task.MaxValue:0}";
            var text = item is null ? $"{title} {count}" : $"{title} {count} · {Shorten(item)}";
            task.Description = Markup.Escape(text);
        }

        private static string Shorten(string text) => text.Length <= 48 ? text : text[..47] + "…";
    }
}
