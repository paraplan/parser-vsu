using System.Globalization;
using System.Text.RegularExpressions;
using Paraplan.Parsers.Vsu.Discovery;
using Paraplan.Parsers.Vsu.Parsing;
using Group = Paraplan.Parsers.Vsu.Parsing.Group;

namespace Paraplan.Parsers.Vsu.Merging;

/// <summary>Merges parsed files that overlap, following the rules agreed for VSU.</summary>
/// <remarks>
/// <para>
/// <b>Classes.</b> A class schedule describes a group's whole day, so a day is never assembled from two files:
/// that would double classes and bring back cancelled ones. For every group and day the file is chosen by:
/// </para>
/// <list type="number">
/// <item>the narrower period: a weekly change beats a schedule for the month;</item>
/// <item>then the newer version: the one published on the site later.</item>
/// </list>
/// <para>
/// File names are not used: «Изменения в расписании» is sometimes the full schedule.
/// Files with identical content (one export uploaded under several names) simply merge.
/// </para>
/// <para>
/// <b>Foreign students.</b> Foreign students of a group may have a file of their own («ИнГр», «Ин. гражд.»):
/// the group's classes, with Russian as a foreign language in place of some. Such a group keeps the group's name,
/// so it is renamed: «Юриспруденция_ВЭД (ИнГр)». It is a different audience, not a version of the same schedule.
/// </para>
/// <para>
/// <b>Sessions.</b> A session schedule lists only some days, so entries from all files are combined, without duplicates.
/// Class schedules list exams and credit tests too («Экз», «Зач», «Конс»), and the two disagree when the session is
/// rescheduled, so between them the newer file wins:
/// </para>
/// <list type="bullet">
/// <item>a newer session schedule moves a subject's exam, credit test or consultation to its own dates,
/// and the class schedule's ones on other days are dropped;</item>
/// <item>an entry at the same time as a class of the same group and subgroup is the same event if the subject
/// matches, and a conflict otherwise, where the newer file stays.</item>
/// </list>
/// </remarks>
public static partial class Merger
{
    /// <summary>Versions published this close to each other cannot be told apart by age.</summary>
    private static readonly TimeSpan SameTime = TimeSpan.FromHours(1);

    private const string Identical = "identical";

    /// <summary>Lesson types the session schedules also cover, in Russian and English files.</summary>
    private static readonly Dictionary<string, Slot> SlotTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Зач"] = Slot.Credit,
        ["credit"] = Slot.Credit,
        ["Экз"] = Slot.Exam,
        ["exam"] = Slot.Exam,
        ["Конс"] = Slot.Consultation,
        ["consultation"] = Slot.Consultation,
    };

    /// <param name="from">Drop everything before this day; null keeps the past.</param>
    public static MergedSchedule Merge(IReadOnlyList<ParsedFile> files, DateOnly? from = null)
    {
        var decisions = new List<string>();

        foreach (var file in files.Where(f => f.FetchError is not null))
            decisions.Add(Format($"«{file.File.Title}» could not be downloaded ({file.FetchError}); the version of {file.Published:yyyy-MM-dd} is used."));

        files = SeparateForeignStudents(files, decisions);
        var sources = files.DistinctBy(f => f.File.Url).ToDictionary(f => f.File.Url);

        var days = MergeDays(files, decisions).ToDictionary(d => (d.Group, d.Date));
        var entries = CombineSessions(files, decisions);
        DropRescheduled(entries, days, sources, decisions);
        var sessions = ResolveClashes(entries, days, sources, decisions);

        var merged = days.Values
            .OrderBy(d => d.Group, StringComparer.Ordinal)
            .ThenBy(d => d.Date)
            .ToList();

        if (from is { } start)
        {
            var pastDays = merged.Count(d => d.Date < start);
            var pastSessions = sessions.Count(s => s.Assessment.Date < start);
            merged = merged.Where(d => d.Date >= start).ToList();
            sessions = sessions.Where(s => s.Assessment.Date >= start).ToList();

            if (pastDays + pastSessions > 0)
                decisions.Add(Format($"Skipped {pastDays} group days and {pastSessions} session entries before {start:yyyy-MM-dd}."));
        }

        return new MergedSchedule(MergeGroups(files), merged, sessions, decisions);
    }

    /// <summary>Gives foreign students of a group a group of their own, see the remarks.</summary>
    private static List<ParsedFile> SeparateForeignStudents(IReadOnlyList<ParsedFile> files, List<string> decisions)
    {
        var groups = files.Where(f => !ForForeignStudents(f.File)).SelectMany(GroupNames).ToHashSet();

        return files.Select(file =>
        {
            // Groups found only in such files are foreign students' own groups («ДошкОбразование_КНР»): no clash.
            var shared = ForForeignStudents(file.File) ? GroupNames(file).Where(groups.Contains).ToHashSet() : [];
            if (shared.Count == 0)
                return file;

            foreach (var name in shared.Order(StringComparer.Ordinal))
                decisions.Add($"«{name}» in «{file.File.Title}» is the group's foreign students: listed as «{ForeignStudents(name)}».");

            string Rename(string name) => shared.Contains(name) ? ForeignStudents(name) : name;

            return file with
            {
                Timetable = file.Timetable is { } timetable
                    ? timetable with
                    {
                        Groups = timetable.Groups.Select(g => g with { Name = Rename(g.Name) }).ToList(),
                        Lessons = timetable.Lessons.Select(l => l with { Group = Rename(l.Group) }).ToList(),
                    }
                    : null,
                Assessments = file.Assessments is { } schedule
                    ? schedule with
                    {
                        Groups = schedule.Groups.Select(g => g with { Name = Rename(g.Name) }).ToList(),
                        Assessments = schedule.Assessments.Select(a => a with { Group = Rename(a.Group) }).ToList(),
                    }
                    : null,
            };
        }).ToList();
    }

    /// <summary>Told by the link text or the file name: «Расписание 1 курс ИнГр», «1 курс_ДФПО_Ин. гражд.xlsx».</summary>
    private static bool ForForeignStudents(ScheduleFile file) =>
        ForeignMarker().IsMatch(file.Title) ||
        ForeignMarker().IsMatch(Uri.UnescapeDataString(Path.GetFileName(file.Url.AbsolutePath)));

    private static string ForeignStudents(string group) => $"{group} (ИнГр)";

    private static IEnumerable<string> GroupNames(ParsedFile file) =>
        (file.Timetable?.Groups ?? file.Assessments?.Groups ?? []).Select(g => g.Name);

    [GeneratedRegex(@"ИнГр|ин\.\s*гражд|иностран", RegexOptions.IgnoreCase)]
    private static partial Regex ForeignMarker();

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

    /// <summary>Entries of all session files, each once; of two identical entries the one from the newer file stays.</summary>
    private static List<(SessionEntry Entry, ParsedFile File)> CombineSessions(IReadOnlyList<ParsedFile> files, List<string> decisions)
    {
        var entries = files
            .Where(f => f.Assessments is not null)
            .OrderByDescending(f => f.Published)
            .ThenBy(f => f.File.Url.AbsoluteUri, StringComparer.Ordinal)
            .SelectMany(f => f.Assessments!.Assessments.Select(a => (Entry: new SessionEntry(f.Assessments.Kind, a, f.File.Url), File: f)))
            .ToList();

        var seen = new HashSet<string>();
        var combined = entries.Where(e => seen.Add(Key(e.Entry.Assessment))).ToList();

        var duplicates = entries.Count - combined.Count;
        if (duplicates > 0)
            decisions.Add($"{duplicates} session entries appeared in several files; kept once.");

        return combined;
    }

    /// <summary>
    /// Drops the class schedule's exams, credit tests and consultations that a newer session schedule has moved
    /// to other days. The newer file knows about the rescheduling; the older one still shows the old dates.
    /// </summary>
    private static void DropRescheduled(
        List<(SessionEntry Entry, ParsedFile File)> entries,
        Dictionary<(string Group, DateOnly Date), GroupDay> days,
        Dictionary<Uri, ParsedFile> sources,
        List<string> decisions)
    {
        var daysOfGroup = days.Keys.ToLookup(k => k.Group);

        foreach (var subject in entries
                     .Where(e => SlotOf(e.Entry) is not null)
                     .GroupBy(e => (e.Entry.Assessment.Group, Subject: e.Entry.Assessment.Subject.ToLowerInvariant(), Slot: SlotOf(e.Entry)!.Value)))
        {
            var (group, _, slot) = subject.Key;
            var newest = subject.MaxBy(e => e.File.Published);
            var dates = subject.Select(e => e.Entry.Assessment.Date).ToHashSet();
            var moved = new SortedSet<DateOnly>();
            string? type = null;

            foreach (var key in daysOfGroup[group])
            {
                var day = days[key];
                if (dates.Contains(day.Date) || newest.File.Published - sources[day.Source].Published < SameTime)
                    continue;

                bool IsStale(Lesson l) =>
                    l.Type is { } t && SlotTypes.TryGetValue(t, out var lessonSlot) && lessonSlot == slot &&
                    SameSubject(l.Subject, newest.Entry.Assessment.Subject);

                var stale = day.Lessons.FirstOrDefault(IsStale);
                if (stale is null)
                    continue;

                type ??= stale.Type;
                days[key] = day with { Lessons = day.Lessons.Where(l => !IsStale(l)).ToList() };
                moved.Add(day.Date);
            }

            if (moved.Count > 0)
                decisions.Add(
                    $"{group}: «{newest.Entry.Assessment.Subject}» ({type}) moved from {Dates(moved)} to {Dates(dates)} " +
                    $"by the newer {KindName(newest.Entry.Kind)} schedule «{newest.File.File.Title}».");
        }
    }

    /// <summary>
    /// Settles entries at the same time as a class: the same subject is the same event and stays a class;
    /// a different one is a conflict, where the newer file stays.
    /// </summary>
    private static List<SessionEntry> ResolveClashes(
        List<(SessionEntry Entry, ParsedFile File)> entries,
        Dictionary<(string Group, DateOnly Date), GroupDay> days,
        Dictionary<Uri, ParsedFile> sources,
        List<string> decisions)
    {
        var sessions = new List<SessionEntry>();
        var sameAsClass = 0;

        foreach (var (entry, file) in entries)
        {
            var assessment = entry.Assessment;
            var clashing = days.TryGetValue((assessment.Group, assessment.Date), out var day)
                ? day.Lessons.Where(l => Collides(l, assessment)).ToList()
                : [];

            if (day is null || clashing.Count == 0)
            {
                sessions.Add(entry);
                continue;
            }

            if (clashing.Any(l => SameSubject(l.Subject, assessment.Subject)))
            {
                sameAsClass++;
                continue;
            }

            var classes = sources[day.Source];
            var conflict =
                Format($"{assessment.Group} {assessment.Date:yyyy-MM-dd} {assessment.Start:HH:mm}: ") +
                $"the session schedule says «{assessment.Subject}», the class schedule says «{clashing[0].Subject}»; ";

            if (file.Published - classes.Published >= SameTime)
            {
                days[(day.Group, day.Date)] = day with { Lessons = day.Lessons.Where(l => !clashing.Contains(l)).ToList() };
                sessions.Add(entry);
                decisions.Add(conflict + "the session schedule wins (newer version).");
            }
            else
            {
                var reason = classes.Published - file.Published >= SameTime ? "newer version" : "AMBIGUOUS: published at the same time";
                decisions.Add(conflict + $"the class schedule wins ({reason}).");
            }
        }

        if (sameAsClass > 0)
            decisions.Add($"{sameAsClass} session entries are also in the class schedules; kept there.");

        return sessions
            .OrderBy(s => s.Assessment.Group, StringComparer.Ordinal)
            .ThenBy(s => s.Assessment.Date)
            .ThenBy(s => s.Assessment.Start)
            .ToList();
    }

    /// <summary>What a session entry is, in the terms of a class schedule's lesson type.</summary>
    private enum Slot { Credit, Exam, Consultation }

    private static Slot? SlotOf(SessionEntry entry) =>
        entry.Kind == AssessmentKind.Defense ? null
        : entry.Assessment.IsConsultation ? Slot.Consultation
        : entry.Kind == AssessmentKind.Credit ? Slot.Credit
        : Slot.Exam;

    private static string KindName(AssessmentKind kind) => kind switch
    {
        AssessmentKind.Credit => "credit",
        AssessmentKind.Exam => "exam",
        _ => "defense",
    };

    /// <summary>Days as ranges of consecutive dates: «2026-11-30, 2026-12-02 – 2026-12-04».</summary>
    private static string Ranges(IEnumerable<DateOnly> dates)
    {
        var ranges = new List<(DateOnly From, DateOnly To)>();
        foreach (var date in dates.Distinct().Order())
        {
            if (ranges.Count > 0 && ranges[^1].To.AddDays(1) == date)
                ranges[^1] = (ranges[^1].From, date);
            else
                ranges.Add((date, date));
        }

        return string.Join(", ", ranges.Select(r => r.From == r.To
            ? Format($"{r.From:yyyy-MM-dd}")
            : Format($"{r.From:yyyy-MM-dd} – {r.To:yyyy-MM-dd}")));
    }

    private static string Dates(IEnumerable<DateOnly> dates) =>
        string.Join(", ", dates.Order().Select(d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));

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
        $"{l.Number}|{l.Start:HH:mm}|{l.End:HH:mm}|{string.Join(',', l.Subgroups)}|{l.Audience}|{l.Subject}|{l.Type}|{l.Teacher}|{l.Room}");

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
        var when = Ranges(slots.Select(s => s.Date));

        return reason == Identical
            ? $"{who}, {when}: «{winner.File.Title}» and «{loser.File.Title}» are identical."
            : $"{who}, {when}: «{winner.File.Title}» over «{loser.File.Title}» ({reason}).";
    }

    private static string Format(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
