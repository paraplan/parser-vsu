using Paraplan.Parsers.Vsu.Parsing;

namespace Paraplan.Parsers.Vsu.Tests.Parsing;

/// <remarks>Expected values were taken from the same files with an independent openpyxl script.</remarks>
public class TimetableSheetTests
{
    [Theory]
    [InlineData("pedagogicheskij-full-time-1", 5, 121)]
    [InlineData("obucheniya-inostrannykh-grazhdan-full-time-1", 5, 95)]
    [InlineData("yuridicheskij-part-time", 16, 112)]
    [InlineData("fizicheskoj-kultury-i-sporta-full-time", 16, 431)]
    public void Reads_every_group_and_lesson(string fixture, int groups, int lessons)
    {
        var timetable = Parse(fixture);

        Assert.Equal(groups, timetable.Groups.Count);
        Assert.Equal(lessons, timetable.Lessons.Count);
    }

    [Fact]
    public void Reads_week_from_title()
    {
        var timetable = Parse("yuridicheskij-part-time");

        Assert.Equal(new DateOnly(2026, 12, 7), timetable.From);
        Assert.Equal(new DateOnly(2026, 12, 12), timetable.To);
    }

    [Fact]
    public void Reads_group_header()
    {
        var groups = Parse("pedagogicheskij-full-time-1").Groups;

        var preschool = groups[0];
        Assert.Equal("26ДО1д", preschool.Name);
        Assert.Equal(1, preschool.Course);
        Assert.Equal("Дошкольное образование", preschool.Specialty);
        Assert.Equal(new[] { "26ДО1д_1", "26ДО1д_2" }, preschool.Subgroups);

        Assert.Equal(new[] { "26НО2д_1" }, groups.Single(g => g.Name == "26НО2д").Subgroups);
    }

    [Fact]
    public void Reads_faculty_and_study_form_from_file()
    {
        var timetable = Parse("pedagogicheskij-full-time-1");

        Assert.Equal("Педагогический", timetable.Faculty);
        Assert.Equal(StudyForm.FullTime, timetable.StudyForm);
        Assert.All(timetable.Groups, g => Assert.Equal(StudyForm.FullTime, g.StudyForm));
    }

    [Fact]
    public void Reads_part_time_groups()
    {
        var timetable = Parse("yuridicheskij-part-time");

        Assert.Equal(StudyForm.PartTime, timetable.StudyForm);
        Assert.Equal(StudyForm.PartTime, timetable.Groups.Single(g => g.Name == "26Пр1зс").StudyForm);
        Assert.Equal(StudyForm.PartTime, timetable.Groups.Single(g => g.Name == "25Пр1з").StudyForm);
    }

    [Fact]
    public void Reads_english_file_header()
    {
        var timetable = Parse("obucheniya-inostrannykh-grazhdan-full-time-1");

        Assert.Equal("The faculty of foreign citizens training", timetable.Faculty);
        Assert.Equal(StudyForm.FullTime, timetable.StudyForm);
        Assert.Equal(StudyForm.FullTime, timetable.Groups.Single(g => g.Name == "26ДЗ1д_АНГЛ").StudyForm);
    }

    [Fact]
    public void Drops_trailing_period_from_specialty()
    {
        // «Правоведение.» in the file.
        var groups = Parse("yuridicheskij-part-time").Groups;

        Assert.DoesNotContain(groups, g => g.Specialty.EndsWith('.'));
    }

    [Fact]
    public void Reads_groups_with_three_subgroups()
    {
        var group = Parse("yuridicheskij-part-time").Groups.Single(g => g.Name == "26Пр1зс");

        Assert.Equal(new[] { "26Пр1зс_1", "26Пр1зс_2", "26Пр1зс_3" }, group.Subgroups);
    }

    [Fact]
    public void Reads_lesson_for_whole_group()
    {
        var lesson = Parse("pedagogicheskij-full-time-1").Lessons[0];

        Assert.Equal("26ДО1д", lesson.Group);
        Assert.Equal(new[] { "26ДО1д_1", "26ДО1д_2" }, lesson.Subgroups);
        Assert.Equal(new DateOnly(2026, 11, 30), lesson.Date);
        Assert.Equal(1, lesson.Number);
        Assert.Equal(new TimeOnly(8, 0), lesson.Start);
        Assert.Equal(new TimeOnly(9, 25), lesson.End);
        Assert.Equal("Дошкольная педагогика", lesson.Subject);
        Assert.Equal("Лек", lesson.Type);
        Assert.Equal("Слепцова Л. Ю.", lesson.Teacher);
        Assert.Equal("ауд. 210 (ПФ)", lesson.Room);
    }

    [Fact]
    public void Reads_separate_lessons_for_subgroups()
    {
        var lessons = Parse("fizicheskoj-kultury-i-sporta-full-time").Lessons
            .Where(l => l.Group == "26ОФК2д" && l.Date == new DateOnly(2026, 11, 30) && l.Number == 1)
            .ToList();

        Assert.Equal(2, lessons.Count);
        Assert.Equal(new[] { "26ОФК2д_1" }, lessons[0].Subgroups);
        Assert.Equal("Биохимия", lessons[0].Subject);
        Assert.Equal("Кацнельсон Е. И.", lessons[0].Teacher);

        Assert.Equal(new[] { "26ОФК2д_2" }, lessons[1].Subgroups);
        Assert.Equal("Анатомия", lessons[1].Subject);
        Assert.Equal("Малах О. Н.", lessons[1].Teacher);
    }

    [Fact]
    public void Takes_class_times_from_the_file()
    {
        // The Faculty of Pedagogy has its own bell schedule after the 5th class.
        var sixth = Parse("pedagogicheskij-full-time-1").Lessons.First(l => l.Number == 6);

        Assert.Equal(new TimeOnly(16, 15), sixth.Start);
        Assert.Equal(new TimeOnly(17, 40), sixth.End);
    }

    [Fact]
    public void Keeps_parentheses_with_a_dot_in_subject()
    {
        var lesson = Parse("pedagogicheskij-full-time-1").Lessons.First(l => l.Subject.StartsWith("Физ.культура"));

        Assert.Equal("Физ.культура(спец.группа)", lesson.Subject);
        Assert.Null(lesson.Type);
    }

    [Fact]
    public void Reads_english_timetable()
    {
        var timetable = Parse("obucheniya-inostrannykh-grazhdan-full-time-1");

        Assert.Equal(new DateOnly(2026, 11, 30), timetable.From);
        Assert.Equal("Design of object-spatial environment", timetable.Groups[0].Specialty);

        var lesson = timetable.Lessons.First(l => l.Type == "lecture");
        Assert.Equal(new DateOnly(2026, 11, 30), lesson.Date);
        Assert.Equal("26ПИнж1д_АНГЛ", lesson.Group);
        Assert.Equal("Fundamentals of software engineering", lesson.Subject);
        Assert.Equal("Academic building No. 1, room 408 (33 Moskovsky Avenue)", lesson.Room);
    }

    [Fact]
    public void Rejects_other_layouts()
    {
        // A credit schedule: «РАСПИСАНИЕ ЗАЧЁТОВ» without a week in the title and a different table.
        Assert.Throws<InvalidDataException>(() => TimetableSheet.Parse(Sheet.Load(Fixture.Assessment("pedagogicheskij-credits-1"))));
    }

    [Fact]
    public void Reads_masters_groups_whatever_their_names()
    {
        // Master's groups are named after the program, with or without a number: «Психология», «Биология_1».
        var timetable = Parse("magistratura-full-time-1");

        Assert.Equal("Магистратура", timetable.Faculty);
        Assert.Equal(15, timetable.Groups.Count);
        Assert.All(timetable.Groups, g => Assert.Equal(StudyForm.FullTime, g.StudyForm));
        Assert.All(timetable.Groups, g => Assert.Equal(1, g.Course));

        var psychology = timetable.Groups.Single(g => g.Name == "Психология");
        Assert.Equal("Психология", psychology.Specialty);
        Assert.Empty(psychology.Subgroups);
        Assert.Equal(new[] { "Информатика и ТП_1" }, timetable.Groups.Single(g => g.Name == "Информатика и ТП").Subgroups);
        Assert.Empty(timetable.Groups.Single(g => g.Name == "Биология_1").Subgroups);
        Assert.NotEmpty(timetable.Lessons);
    }

    [Fact]
    public void Reads_distance_schedule_without_subgroup_names()
    {
        // The distance form has no «…_1» anywhere: groups like «Психология_Дист2» repeat in the subgroup row.
        var timetable = Parse("magistratura-distance-2");

        Assert.Equal(5, timetable.Groups.Count);
        Assert.Contains(timetable.Groups, g => g.Name == "Психология_Дист2" && g.Course == 2 && g.StudyForm == StudyForm.PartTime);
        Assert.NotEmpty(timetable.Lessons);
    }

    [Theory]
    [InlineData("РАСПИСАНИЕ УЧЕБНЫХ ЗАНЯТИЙ (30.11.2026 - 05.12.2026)", "31 ноября 2026 г.", "31 ноября")]
    [InlineData("РАСПИСАНИЕ УЧЕБНЫХ ЗАНЯТИЙ (31.11.2026 - 05.12.2026)", "30 ноября 2026 г.", "31.11.2026")]
    public void Reports_a_date_that_does_not_exist(string title, string day, string reported)
    {
        var error = Assert.Throws<InvalidDataException>(() => TimetableSheet.Parse(Week(title, day, "(08:00-09:25)")));

        Assert.Contains(reported, error.Message);
    }

    [Fact]
    public void Reports_a_time_that_does_not_exist()
    {
        var error = Assert.Throws<InvalidDataException>(() =>
            TimetableSheet.Parse(Week("РАСПИСАНИЕ УЧЕБНЫХ ЗАНЯТИЙ (30.11.2026 - 05.12.2026)", "30 ноября 2026 г.", "(25:00-26:25)")));

        Assert.Contains("time not found", error.Message);
    }

    [Fact]
    public void Reads_a_real_excel_date()
    {
        // A date typed in by hand becomes a real Excel date instead of «30 ноября 2026 г.».
        var timetable = TimetableSheet.Parse(
            Week("РАСПИСАНИЕ УЧЕБНЫХ ЗАНЯТИЙ (30.11.2026 - 05.12.2026)", new DateTime(2026, 12, 1), "(08:00-09:25)"));

        Assert.Equal(new DateOnly(2026, 12, 1), Assert.Single(timetable.Lessons).Date);
    }

    /// <summary>The smallest class schedule: one group, one class.</summary>
    private static Sheet Week(string title, object day, string time) => Sheet.FromRows(
    [
        [title],
        ["", "", "", "1 курс"],
        ["", "", "", "Дошкольное образование"],
        ["", "", "", "26ДО1д"],
        ["", "", "", "26ДО1д"],
        ["Понедельник", day, "1", "Педагогика (Лек)"],
        ["", "", time, "Слепцова Л. Ю."],
        ["", "", "", "ауд. 210 (ПФ)"],
    ]);

    private static Timetable Parse(string fixture) => TimetableSheet.Parse(Sheet.Load(Fixture.Timetable(fixture)));
}
