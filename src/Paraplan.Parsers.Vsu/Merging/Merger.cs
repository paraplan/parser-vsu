using System.Globalization;
using Paraplan.Parsers.Vsu.Parsing;

namespace Paraplan.Parsers.Vsu.Merging;

/// <summary>Merges parsed files that overlap, following the rules agreed for VSU.</summary>
/// <remarks>
/// <para>
/// <b>Classes.</b> A class schedule describes a group's whole day, so a day is never assembled from two files:
/// that would double classes and bring back cancelled ones. For every group and day the file is chosen by:
/// </para>
/// <list type="number">
/// <item>the narrower period: a weekly change beats a schedule for the month;</item>
/// <item>then the newer version: the one that appeared on the site later.</item>
/// </list>
/// <para>
/// File names are not used: «Изменения в расписании» is sometimes the full schedule.
/// Files with identical content (one export uploaded under several names) simply merge.
/// </para>
/// <para>
/// <b>Sessions.</b> A session schedule lists only some days, so entries from all files are combined, without duplicates.
/// An entry at the same time as a class of the same group and subgroup is the same event (or a conflict) and is
/// dropped: the class schedule covers a narrower period, so it wins.
/// </para>
/// </remarks>
public static class Merger
{
    /// <summary>Versions published this close to each other cannot be told apart by age.</summary>
    private static readonly TimeSpan SameTime = TimeSpan.FromHours(1);

    private const string Identical = "identical";

    /// <param name="from">Drop everything before this day; null keeps the past.</param>
    public static MergedSchedule Merge(IReadOnlyList<ParsedFile> files, DateOnly? from = null)
    {
        var decisions = new List<string>();
        var days = MergeDays(files, decisions);
        var sessions = MergeSessions(files, days, decisions);

        if (from is { } start)
        {
            var pastDays = days.Count(d => d.Date < start);
            var pastSessions = sessions.Count(s => s.Assessment.Date < start);
            days = days.Where(d => d.Date >= start).ToList();
            sessions = sessions.Where(s => s.Assessment.Date >= start).ToList();

            if (pastDays + pastSessions > 0)
                decisions.Add(Format($"Skipped {pastDays} group days and {pastSessions} session entries before {start:yyyy-MM-dd}."));
        }

        return new MergedSchedule(MergeGroups(files), days, sessions, decisions);
    }

    private static List<GroupDay> MergeDays(IReadOnlyList<ParsedFile> files, List<string> decisions)
    {
        var candidates =
            from file in files
            where file.Timetable is not null
            let timetable = file.Timetable!
            from groupName in timetable.Groups.Select(g => g.Name)
            from date in DatesBetween(timetable.From, timetable.To)
            select (Group: groupName, Date: date, File: file);

        var days = new List<GroupDay>();
        var choices = new Dictionary<(ParsedFile Winner, ParsedFile Loser, string Reason), List<(string Group, DateOnly Date)>>();

        foreach (var slot in candidates
                     .GroupBy(c => (c.Group, c.Date))
                     .OrderBy(s => s.Key.Group, StringComparer.Ordinal)
                     .ThenBy(s => s.Key.Date))
        {
            var (group, date) = slot.Key;
            var ranked = slot
                .Select(c => c.File)
                .OrderBy(Span)
                .ThenByDescending(f => f.Published)
                .ThenBy(f => f.File.Url.AbsoluteUri, StringComparer.Ordinal)
                .ToList();

            var winner = ranked[0];
            var lessons = LessonsOf(winner, group, date);
            days.Add(new GroupDay(group, date, winner.File.Url, lessons));

            foreach (var loser in ranked.Skip(1))
            {
                var reason = Reason(winner, loser, SameLessons(lessons, LessonsOf(loser, group, date)));
                var key = (winner, loser, reason);
                if (!choices.TryGetValue(key, out var slots))
                    choices[key] = slots = [];
                slots.Add((group, date));
            }
        }

        foreach (var ((winner, loser, reason), slots) in choices)
            decisions.Add(Describe(winner, loser, reason, slots));

        return days;
    }

    private static string Reason(ParsedFile winner, ParsedFile loser, bool identical) =>
        identical ? Identical
        : Span(winner) < Span(loser) ? "narrower period"
        : winner.Published - loser.Published >= SameTime ? "newer version"
        : "AMBIGUOUS: same period, published at the same time, different content";

    private static List<SessionEntry> MergeSessions(IReadOnlyList<ParsedFile> files, List<GroupDay> days, List<string> decisions)
    {
        var dayIndex = days.ToDictionary(d => (d.Group, d.Date));

        // Newest first, so of two identical entries the one from the newer file stays.
        var entries = files
            .Where(f => f.Assessments is not null)
            .OrderByDescending(f => f.Published)
            .ThenBy(f => f.File.Url.AbsoluteUri, StringComparer.Ordinal)
            .SelectMany(f => f.Assessments!.Assessments.Select(a => new SessionEntry(f.Assessments.Kind, a, f.File.Url)));

        var sessions = new List<SessionEntry>();
        var seen = new HashSet<string>();
        var duplicates = 0;
        var sameAsClass = 0;

        foreach (var entry in entries)
        {
            var assessment = entry.Assessment;
            if (!seen.Add(Key(assessment)))
            {
                duplicates++;
                continue;
            }

            if (dayIndex.TryGetValue((assessment.Group, assessment.Date), out var day) &&
                day.Lessons.FirstOrDefault(l => Collides(l, assessment)) is { } lesson)
            {
                if (SameSubject(lesson.Subject, assessment.Subject))
                    sameAsClass++;
                else
                    decisions.Add(
                        Format($"{assessment.Group} {assessment.Date:yyyy-MM-dd} {assessment.Start:HH:mm}: ") +
                        $"the session schedule says «{assessment.Subject}», the class schedule says «{lesson.Subject}»; " +
                        "the class schedule wins (narrower period).");
                continue;
            }

            sessions.Add(entry);
        }

        if (duplicates > 0)
            decisions.Add($"{duplicates} session entries appeared in several files; kept once.");
        if (sameAsClass > 0)
            decisions.Add($"{sameAsClass} session entries are also in the class schedules; kept there.");

        return sessions
            .OrderBy(s => s.Assessment.Group, StringComparer.Ordinal)
            .ThenBy(s => s.Assessment.Date)
            .ThenBy(s => s.Assessment.Start)
            .ToList();
    }

    /// <summary>One entry per group name; class schedules describe groups best, then newer files.</summary>
    private static List<Group> MergeGroups(IReadOnlyList<ParsedFile> files) =>
        files
            .OrderBy(f => f.Timetable is null)
            .ThenByDescending(f => f.Published)
            .SelectMany(f => f.Timetable?.Groups ?? f.Assessments?.Groups ?? [])
            .DistinctBy(g => g.Name)
            .OrderBy(g => g.Name, StringComparer.Ordinal)
            .ToList();

    private static int Span(ParsedFile file) => file.Timetable!.To.DayNumber - file.Timetable.From.DayNumber;

    private static List<Lesson> LessonsOf(ParsedFile file, string group, DateOnly date) =>
        file.Timetable!.Lessons.Where(l => l.Group == group && l.Date == date).ToList();

    private static bool SameLessons(IReadOnlyList<Lesson> first, IReadOnlyList<Lesson> second) =>
        first.Select(Key).SequenceEqual(second.Select(Key));

    /// <summary>At the same time, for the same people: the whole group or a shared subgroup.</summary>
    private static bool Collides(Lesson lesson, Assessment assessment) =>
        lesson.Start == assessment.Start &&
        (lesson.Subgroups.Count == 0 || assessment.Subgroups.Count == 0 || lesson.Subgroups.Intersect(assessment.Subgroups).Any());

    private static bool SameSubject(string first, string second) =>
        string.Equals(first, second, StringComparison.OrdinalIgnoreCase);

    private static string Key(Lesson l) => Format(
        $"{l.Number}|{l.Start:HH:mm}|{l.End:HH:mm}|{string.Join(',', l.Subgroups)}|{l.Subject}|{l.Type}|{l.Teacher}|{l.Room}");

    private static string Key(Assessment a) => Format(
        $"{a.Group}|{a.Date:yyyy-MM-dd}|{a.Start:HH:mm}|{string.Join(',', a.Subgroups)}|{a.Subject.ToLowerInvariant()}|{a.IsConsultation}");

    private static IEnumerable<DateOnly> DatesBetween(DateOnly from, DateOnly to)
    {
        for (var date = from; date <= to; date = date.AddDays(1))
            yield return date;
    }

    /// <summary>«23Пс1з, 2026-11-30 – 2026-12-05: «…» over «…» (narrower period).»</summary>
    private static string Describe(ParsedFile winner, ParsedFile loser, string reason, List<(string Group, DateOnly Date)> slots)
    {
        var groups = slots.Select(s => s.Group).Distinct().ToList();
        var who = groups.Count <= 3 ? string.Join(", ", groups) : $"{groups.Count} groups";
        var when = Format($"{slots.Min(s => s.Date):yyyy-MM-dd} – {slots.Max(s => s.Date):yyyy-MM-dd}");

        return reason == Identical
            ? $"{who}, {when}: «{winner.File.Title}» and «{loser.File.Title}» are identical."
            : $"{who}, {when}: «{winner.File.Title}» over «{loser.File.Title}» ({reason}).";
    }

    private static string Format(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
