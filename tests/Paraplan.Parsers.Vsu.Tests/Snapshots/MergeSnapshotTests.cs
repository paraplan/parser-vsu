using System.Text;
using Paraplan.Parsers.Vsu.Discovery;
using Paraplan.Parsers.Vsu.Merging;
using Paraplan.Parsers.Vsu.Parsing;

namespace Paraplan.Parsers.Vsu.Tests.Snapshots;

/// <summary>
/// The whole merge of real files that overlap in every way the site has: identical exports, a weekly change over a
/// monthly schedule, a rescheduled session, foreign students with a file of their own. Merge rules interact,
/// so a change to one of them shows up here wherever it lands, not only in the case its own test checks.
/// </summary>
/// <remarks>
/// Written as plain lines, one per decision, day and lesson, so a diff reads like a list of what changed.
/// </remarks>
public class MergeSnapshotTests
{
    private static readonly TimeSpan Minsk = TimeSpan.FromHours(3);

    [Fact]
    public Task Merges_overlapping_files()
    {
        ParsedFile[] files =
        [
            // Pedagogy: one part-time export uploaded under two names.
            Timetable("pedagogicheskij-part-time-general", "Расписание общее", new(2026, 11, 27, 12, 0, 0, Minsk)),
            Timetable("pedagogicheskij-part-time-23do2z", "Расписание 23ДО2з с 30.11.-05.12.26", new(2026, 11, 27, 12, 1, 0, Minsk)),

            // Social pedagogy: a change for one week over the schedule for the month.
            Timetable("sotsialnoj-pedagogiki-i-psikhologii-23ps1z-month", "Расписание 4 курс 23Пс1з 16.11.2026-10.12.2026", new(2026, 11, 13, 12, 0, 0, Minsk)),
            Timetable("sotsialnoj-pedagogiki-i-psikhologii-23ps1z-week-change", "Изменение в расписании занятий на неделю 4 курс 23Пс1з", new(2026, 11, 27, 12, 0, 0, Minsk)),

            // Law: class schedules from October, session schedules from December that moved the session.
            Timetable("yuridicheskij-part-time-from-21-12", "Расписание с 21.12", new(2026, 10, 27, 13, 56, 0, Minsk)),
            Timetable("yuridicheskij-part-time-from-28-12", "Расписание с 28.12", new(2026, 10, 16, 15, 18, 0, Minsk)),
            Assessments("yuridicheskij-part-time-credits-4", "Расписание зачетов 4 курс", new(2026, 12, 1, 15, 20, 0, Minsk)),
            Assessments("yuridicheskij-part-time-exams-4", "Расписание экзаменов 4 курс", new(2026, 12, 1, 15, 26, 0, Minsk)),

            // Master's: the group's foreign students have a file of their own; cells shared by parts of a group.
            Timetable("magistratura-full-time-1", "Расписание 1 курс с 30.11", new(2026, 11, 27, 15, 52, 0, Minsk)),
            Timetable("magistratura-full-time-1-foreign", "Расписание 1 курс ИнГр с 30.11", new(2026, 11, 27, 10, 45, 0, Minsk)),
        ];

        return Verify(Describe(Merger.Merge(files)))
            .UseDirectory("merging")
            .UseFileName("overlapping-files");
    }

    private static string Describe(MergedSchedule merged)
    {
        var text = new StringBuilder();

        text.AppendLine("Decisions");
        foreach (var decision in merged.Decisions)
            text.AppendLine($"  {(decision.IsAmbiguous ? "! " : "")}{decision}");

        text.AppendLine().AppendLine("Groups");
        foreach (var group in merged.Groups)
        {
            var subgroups = group.Subgroups.Count > 0 ? $" [{string.Join(", ", group.Subgroups)}]" : "";
            var audiences = group.Audiences is { } list ? $" {{{string.Join(", ", list)}}}" : "";
            text.AppendLine($"  {group.Name}: {group.StudyForm}, {group.Course}, {group.Specialty}{subgroups}{audiences}");
        }

        text.AppendLine().AppendLine("Days");
        foreach (var day in merged.Days)
        {
            text.AppendLine($"  {day.Group} {day.Date:yyyy-MM-dd} ← {Name(day.Source)}{(day.Lessons.Count == 0 ? ": no classes" : "")}");
            foreach (var l in day.Lessons)
            {
                var subgroups = l.Subgroups.Count > 0 ? $" [{string.Join(", ", l.Subgroups)}]" : "";
                var audience = l.Audience is { } part ? $" {{{part}}}" : "";
                text.AppendLine($"    {l.Number} {l.Start:HH:mm}–{l.End:HH:mm} {l.Subject} ({l.Type}){subgroups}{audience} · {l.Teacher} · {l.Room}");
            }
        }

        text.AppendLine().AppendLine("Sessions");
        foreach (var s in merged.Sessions)
        {
            var a = s.Assessment;
            var subgroups = a.Subgroups.Count > 0 ? $" [{string.Join(", ", a.Subgroups)}]" : "";
            var consultation = a.IsConsultation ? "consultation before " : "";
            text.AppendLine(
                $"  {a.Group} {a.Date:yyyy-MM-dd} {a.Start:HH:mm} {consultation}{s.Kind}: {a.Subject}{subgroups} · " +
                $"{string.Join(", ", a.Teachers)} · {a.Room}{(a.Note is { } note ? $" · {note}" : "")} ← {Name(s.Source)}");
        }

        return text.ToString();
    }

    private static string Name(Uri source) => Path.GetFileNameWithoutExtension(source.AbsolutePath);

    private static ParsedFile Timetable(string fixture, string title, DateTimeOffset published) =>
        new(File(fixture, title), fixture, published, TimetableSheet.Parse(Sheet.Load(Fixture.Timetable(fixture))), null, [], null);

    private static ParsedFile Assessments(string fixture, string title, DateTimeOffset published) =>
        new(File(fixture, title), fixture, published, null, AssessmentSheet.Parse(Sheet.Load(Fixture.Assessment(fixture))), [], null);

    private static ScheduleFile File(string fixture, string title) =>
        new(new Faculty("fixtures", "Fixtures"), title, new Uri($"https://www.vsu.by/images/rasp/{fixture}.xlsx"), ScheduleKind.Unknown);
}
