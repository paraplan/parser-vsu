using Paraplan.Parsers.Vsu.Parsing;

namespace Paraplan.Parsers.Vsu.Merging;

/// <summary>
/// Everything the files say, merged into one schedule: exactly one class schedule per group and day,
/// and session entries without duplicates.
/// </summary>
/// <param name="Decisions">Every choice between files, so a person can check it, see <see cref="Decision"/>.</param>
public sealed record MergedSchedule(
    IReadOnlyList<Group> Groups,
    IReadOnlyList<GroupDay> Days,
    IReadOnlyList<SessionEntry> Sessions,
    IReadOnlyList<Decision> Decisions);

/// <summary>A group's classes on one day, all taken from one file.</summary>
/// <param name="Lessons">Empty means no classes: the file covers the day and lists none for the group.</param>
public sealed record GroupDay(string Group, DateOnly Date, Uri Source, IReadOnlyList<Lesson> Lessons);

/// <summary>A credit test, exam, consultation or defense, and the file it came from.</summary>
public sealed record SessionEntry(AssessmentKind Kind, Assessment Assessment, Uri Source);
