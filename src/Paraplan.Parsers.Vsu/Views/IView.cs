using Paraplan.Parsers.Vsu.Discovery;
using Paraplan.Parsers.Vsu.Merging;

namespace Paraplan.Parsers.Vsu.Views;

/// <summary>
/// Shows a run to whoever watches it. <see cref="Pipeline"/> says what happened; a view decides how it looks:
/// <see cref="TerminalView"/> for a person at a terminal, <see cref="PlainView"/> for CI logs and pipes.
/// </summary>
internal interface IView
{
    void Start();

    /// <summary>Runs one stage of the run, showing its progress while it goes.</summary>
    /// <param name="total">How many items the stage has; null when it is not known in advance.</param>
    Task<T> StageAsync<T>(string title, int? total, Func<IStageProgress, Task<T>> work);

    /// <summary>A request failed for a moment and is being retried.</summary>
    void Retry(string message);

    void Discovered(CrawlResult crawl, TimeSpan elapsed);

    void Fetched(IReadOnlyList<Faculty> pages, IReadOnlyList<FetchedFile> files, TimeSpan elapsed);

    void ReadArchive(DirectoryInfo data, int files);

    void Parsed(IReadOnlyList<ParsedFile> files, IReadOnlyList<SlowFile> slow, TimeSpan elapsed);

    void Merged(MergedSchedule merged, DateOnly? from, TimeSpan elapsed);

    void Written(FileInfo output);

    /// <param name="errors">Everything that went wrong, «url: what», in the order it happened.</param>
    void Finished(IReadOnlyList<string> errors, TimeSpan elapsed);
}

/// <summary>Lets a stage report its progress.</summary>
internal interface IStageProgress
{
    /// <summary>One more item is done.</summary>
    /// <param name="item">What it was, to show while the stage runs.</param>
    void Advance(string? item = null);
}

/// <summary>What became of one file in the fetch stage.</summary>
internal sealed record FetchedFile(ScheduleFile File, FetchOutcome Outcome, TimeSpan Elapsed);

internal enum FetchOutcome
{
    New,
    Changed,
    /// <summary>The server said 304, or the same content came again.</summary>
    Unchanged,
    /// <summary>The download failed; the version from an earlier run stands in.</summary>
    Kept,
    /// <summary>The download failed and there is no earlier version.</summary>
    Failed,
}

/// <summary>A file that took noticeably long to parse.</summary>
internal sealed record SlowFile(ScheduleFile File, TimeSpan Elapsed);

/// <summary>Shared by the views, so both say the same things the same way.</summary>
internal static class Show
{
    /// <summary>Single downloads slower than this are pointed out: usually trouble on the site.</summary>
    public static readonly TimeSpan SlowDownload = TimeSpan.FromSeconds(2);

    /// <summary>«850 ms» or «3.8 s».</summary>
    public static string Elapsed(TimeSpan elapsed) =>
        elapsed.TotalSeconds < 1 ? $"{elapsed.TotalMilliseconds:0} ms" : $"{elapsed.TotalSeconds:0.0} s";

    /// <summary>«48 class schedules · 6392 lessons · 43 session schedules · 620 entries».</summary>
    public static string Parsed(IReadOnlyList<ParsedFile> files)
    {
        var timetables = files.Where(f => f.Timetable is not null).ToList();
        var sessions = files.Where(f => f.Assessments is not null).ToList();
        return $"{timetables.Count} class schedules · {timetables.Sum(f => f.Timetable!.Lessons.Count)} lessons · " +
               $"{sessions.Count} session schedules · {sessions.Sum(f => f.Assessments!.Assessments.Count)} entries";
    }

    /// <summary>«279 groups · 2388 group days · 620 session entries».</summary>
    public static string Merged(MergedSchedule merged) =>
        $"{merged.Groups.Count} groups · {merged.Days.Count} group days · {merged.Sessions.Count} session entries";

    public static string Range(DateOnly? from) => from is { } start ? $"from {start:yyyy-MM-dd}" : "past included";

    /// <summary>
    /// Decisions grouped by what they are, the ones a person must look at first.
    /// Identical files and counters go last: they are bookkeeping, nothing was really chosen.
    /// </summary>
    public static IEnumerable<(DecisionGroup Group, IReadOnlyList<Decision> Decisions)> Grouped(IEnumerable<Decision> decisions) =>
        decisions
            .GroupBy(GroupOf)
            .OrderBy(g => g.Key)
            .Select(g => (g.Key, (IReadOnlyList<Decision>)g.ToList()));

    private static DecisionGroup GroupOf(Decision decision) => decision switch
    {
        { IsAmbiguous: true } => DecisionGroup.Ambiguous,
        ArchivedVersion => DecisionGroup.Archived,
        Clash => DecisionGroup.Clashes,
        Rescheduled => DecisionGroup.Rescheduled,
        ForeignStudents => DecisionGroup.Foreign,
        DayChoice { Reason: DayChoiceReason.Identical } => DecisionGroup.Identical,
        DayChoice => DecisionGroup.Chosen,
        _ => DecisionGroup.Counts,
    };
}

/// <summary>Kinds of decisions as a person reads them, most urgent first.</summary>
internal enum DecisionGroup
{
    Ambiguous,
    Archived,
    Clashes,
    Rescheduled,
    Foreign,
    Chosen,
    Identical,
    Counts,
}
