namespace Paraplan.Parsers.Vsu.Parsing;

/// <summary>
/// Sanity checks for parsed data. A file can parse without errors and still be garbage
/// (a shifted column, a wrong header row); these checks catch that on live data,
/// where there is no expected result to compare with.
/// </summary>
/// <remarks>Limits come from real VSU files: weeks of 5–24 days, sessions of up to ~2.5 months.</remarks>
public static class Plausibility
{
    private const int MaxWeekDays = 31;
    private const int MaxSessionDays = 183;

    public static IReadOnlyList<string> Check(Timetable timetable)
    {
        var problems = new List<string>();

        if (timetable.Groups.Count == 0)
            problems.Add("No groups.");

        if (timetable.To < timetable.From || timetable.To.DayNumber - timetable.From.DayNumber > MaxWeekDays)
            problems.Add($"Implausible week {timetable.From:yyyy-MM-dd} – {timetable.To:yyyy-MM-dd}.");

        foreach (var lesson in timetable.Lessons)
        {
            if (lesson.Date < timetable.From || lesson.Date > timetable.To)
                problems.Add($"{Describe(lesson)}: outside the week.");

            if (lesson.Start >= lesson.End)
                problems.Add($"{Describe(lesson)}: starts at {lesson.Start:HH:mm}, ends at {lesson.End:HH:mm}.");
        }

        return problems;
    }

    public static IReadOnlyList<string> Check(AssessmentSchedule schedule)
    {
        var problems = new List<string>();

        if (schedule.Groups.Count == 0)
            problems.Add("No groups.");

        if (schedule.Assessments.Count == 0)
            problems.Add("No entries.");
        else
        {
            var first = schedule.Assessments.Min(a => a.Date);
            var last = schedule.Assessments.Max(a => a.Date);
            if (last.DayNumber - first.DayNumber > MaxSessionDays)
                problems.Add($"Dates span {first:yyyy-MM-dd} – {last:yyyy-MM-dd}, longer than a session.");
        }

        foreach (var assessment in schedule.Assessments.Where(a => a.Subject.Length == 0))
            problems.Add($"{assessment.Group} {assessment.Date:yyyy-MM-dd}: no subject.");

        return problems;
    }

    private static string Describe(Lesson lesson) =>
        $"{lesson.Group} {lesson.Date:yyyy-MM-dd} #{lesson.Number} «{lesson.Subject}»";
}
