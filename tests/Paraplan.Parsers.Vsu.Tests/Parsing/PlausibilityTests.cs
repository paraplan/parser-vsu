using Paraplan.Parsers.Vsu.Parsing;

namespace Paraplan.Parsers.Vsu.Tests.Parsing;

public class PlausibilityTests
{
    [Theory]
    [InlineData("pedagogicheskij-full-time-1")]
    [InlineData("obucheniya-inostrannykh-grazhdan-full-time-1")]
    [InlineData("yuridicheskij-part-time")]
    [InlineData("fizicheskoj-kultury-i-sporta-full-time")]
    public void Real_timetables_are_plausible(string fixture)
    {
        Assert.Empty(Plausibility.Check(TimetableSheet.Parse(Sheet.Load(Fixture.Timetable(fixture)))));
    }

    [Theory]
    [InlineData("sotsialnoj-pedagogiki-i-psikhologii-exams-1", ".xlsx")]
    [InlineData("pedagogicheskij-credits-1", ".xlsx")]
    [InlineData("fakultet-gumanitarnogo-znaniya-i-kommunikacij-defenses-io", ".xls")]
    public void Real_assessment_schedules_are_plausible(string fixture, string extension)
    {
        Assert.Empty(Plausibility.Check(AssessmentSheet.Parse(Sheet.Load(Fixture.Assessment(fixture, extension)))));
    }

    [Fact]
    public void Flags_lesson_outside_the_week()
    {
        var timetable = Week(LessonOn(new DateOnly(2026, 12, 14), new TimeOnly(8, 0), new TimeOnly(9, 25)));

        Assert.Contains(Plausibility.Check(timetable), p => p.Contains("outside the week"));
    }

    [Fact]
    public void Flags_lesson_ending_before_it_starts()
    {
        var timetable = Week(LessonOn(new DateOnly(2026, 11, 30), new TimeOnly(9, 25), new TimeOnly(8, 0)));

        Assert.Contains(Plausibility.Check(timetable), p => p.Contains("starts at 09:25, ends at 08:00"));
    }

    [Fact]
    public void Flags_empty_assessment_schedule()
    {
        var schedule = new AssessmentSchedule(null, StudyForm.FullTime, AssessmentKind.Exam, "РАСПИСАНИЕ ЭКЗАМЕНОВ", [], []);

        Assert.Equal(new[] { "No groups.", "No entries." }, Plausibility.Check(schedule));
    }

    private static Timetable Week(Lesson lesson) =>
        new("Педагогический", StudyForm.FullTime, new DateOnly(2026, 11, 30), new DateOnly(2026, 12, 5), [Preschool], [lesson]);

    private static readonly Group Preschool = new("26ДО1д", StudyForm.FullTime, 1, "Дошкольное образование", ["26ДО1д_1"]);

    private static Lesson LessonOn(DateOnly date, TimeOnly start, TimeOnly end) =>
        new("26ДО1д", ["26ДО1д_1"], date, 1, start, end, "Педагогика", LessonType.Lecture, "Слепцова Л. Ю.", "ауд. 210 (ПФ)");
}
