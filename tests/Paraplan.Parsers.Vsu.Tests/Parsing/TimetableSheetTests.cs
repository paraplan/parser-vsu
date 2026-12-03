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
        Assert.Equal(LessonType.Lecture, lesson.Type);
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

        var lesson = timetable.Lessons.First(l => l.Type == LessonType.Lecture);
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

    [Theory]
    [InlineData("Педагогика (Лек)", "Педагогика", LessonType.Lecture)]
    [InlineData("Педагогика (лек)", "Педагогика", LessonType.Lecture)]
    [InlineData("Pedagogy (lecture)", "Pedagogy", LessonType.Lecture)]
    [InlineData("Генетика (Зачет)", "Генетика", LessonType.Credit)]
    [InlineData("Основы ИТ (лаб.)", "Основы ИТ", LessonType.Lab)]
    [InlineData("Иностранный язык (ПЗ) (англ. яз.)", "Иностранный язык (англ. яз.)", LessonType.Practice)] // What is studied, not who.
    [InlineData("Иностранный язык (английский) (ПЗ)", "Иностранный язык (английский)", LessonType.Practice)]
    [InlineData("Поэтика текста (Лек (off))", "Поэтика текста (off)", LessonType.Lecture)] // A remark on the type is kept.
    [InlineData("Педагогика (Лек offl)", "Педагогика (offl)", LessonType.Lecture)]
    public void Reads_the_type_in_any_spelling_and_place(string cell, string subject, LessonType type)
    {
        var lesson = Assert.Single(OneClass(cell, "Слепцова Л. Ю.", "ауд. 210"));

        Assert.Equal((subject, (LessonType?)type, (string?)null), (lesson.Subject, lesson.Type, lesson.Audience));
    }

    [Theory]
    [InlineData("Физ.культура(спец.группа)")]
    [InlineData("Кураторский час")]
    public void Leaves_parentheses_that_are_not_a_type_in_the_subject(string cell)
    {
        var lesson = Assert.Single(OneClass(cell, "Слепцова Л. Ю.", "ауд. 210"));

        Assert.Equal((cell, (LessonType?)null), (lesson.Subject, lesson.Type));
    }

    [Fact]
    public void Splits_alternatives_in_parentheses_into_parts_of_the_group()
    {
        var lessons = OneClass("Иностранный язык (ПЗ, англ1 / фр)", "Балло Ю.А. / Дорофеенко М. Л.", "ауд. 535 / ауд. Периодика (холл)");

        Assert.Collection(lessons,
            l => Assert.Equal(("Иностранный язык", (LessonType?)LessonType.Practice, "англ1", "Балло Ю. А.", "ауд. 535"), (l.Subject, l.Type, l.Audience, l.Teacher, l.Room)),
            l => Assert.Equal(("Иностранный язык", (LessonType?)LessonType.Practice, "фр", "Дорофеенко М. Л.", "ауд. Периодика (холл)"), (l.Subject, l.Type, l.Audience, l.Teacher, l.Room)));
    }

    [Fact]
    public void Splits_two_classes_side_by_side_and_shares_a_single_room()
    {
        var lessons = OneClass(
            "Иностранный язык (пз, нем) /Основы информационных технологий (Лаб, подгр2)", "Турковская Е.В. / Молодечкина А. А.", "ауд. 302");

        Assert.Collection(lessons,
            l => Assert.Equal(("Иностранный язык", (LessonType?)LessonType.Practice, "нем", "Турковская Е. В.", "ауд. 302"), (l.Subject, l.Type, l.Audience, l.Teacher, l.Room)),
            l => Assert.Equal(("Основы информационных технологий", (LessonType?)LessonType.Lab, "подгр. 2", "Молодечкина А. А.", "ауд. 302"), (l.Subject, l.Type, l.Audience, l.Teacher, l.Room)));
    }

    [Theory]
    [InlineData("Иностранный язык (ПЗ, англ, подгр3 / нем)", "англ, подгр. 3", "нем")]
    [InlineData("Основы ИТ (лаб, 6 подгр)/Основы ИТ (лаб., 3 подгр)", "подгр. 6", "подгр. 3")]
    public void Writes_the_same_subgroup_the_same_way(string subject, string first, string second)
    {
        var lessons = OneClass(subject, "Балло Ю. А. / Алимпиева Е.В.", "ауд. 319/308");

        Assert.Equal(new[] { first, second }, lessons.Select(l => l.Audience));
        Assert.Equal(new[] { "ауд. 319", "ауд. 308" }, lessons.Select(l => l.Room)); // «ауд.» is written once.
    }

    [Fact]
    public void Keeps_a_slash_inside_parentheses_and_a_class_without_parts_whole()
    {
        var lesson = Assert.Single(OneClass(
            "Harmony and polyphony (lecture)", "Hodchenkova-Dubina O.V.", "Academic building No. 2, room 315 (Chekhov street 11/44)"));

        Assert.Equal("Academic building No. 2, room 315 (Chekhov street 11/44)", lesson.Room);
        Assert.Null(lesson.Audience);
    }

    [Fact]
    public void Lists_a_subgroup_heading_two_columns_once()
    {
        // «23МО1з_1» heads two columns, one per intake with its own specialty wording.
        var lesson = Assert.Single(OneClass("Педагогика (Лек)", "Слепцова Л. Ю.", "ауд. 210", subgroups: ["26ДО1д_1", "26ДО1д_1"]));

        Assert.Equal(new[] { "26ДО1д_1" }, lesson.Subgroups);
    }

    [Fact]
    public void Gives_parts_to_subgroups_in_column_order_when_the_cell_does_not_say()
    {
        var lessons = OneClass("Химия (Лаб) / Физика (Лаб)", "Иванов И. И. / Петров П. П.", "ауд. 1 / ауд. 2", subgroups: ["26ДО1д_1", "26ДО1д_2"]);

        Assert.Equal(new[] { "26ДО1д_1", "26ДО1д_2" }, lessons.Select(l => Assert.Single(l.Subgroups)));
        Assert.Equal(new[] { "Химия", "Физика" }, lessons.Select(l => l.Subject));
    }

    [Fact]
    public void Lists_the_parts_a_group_has()
    {
        // Real master's file: lab subgroups of «Основы информационных технологий» and language groups.
        var timetable = Parse("magistratura-full-time-1");

        var npd = timetable.Groups.Single(g => g.Name == "НПД");
        Assert.Contains("подгр. 6", npd.Audiences!);
        Assert.Contains(timetable.Lessons, l => l is { Group: "НПД", Audience: "подгр. 3", Teacher: "Сипаков И. Е.", Room: "ауд. 308" });
    }

    /// <summary>A class schedule with one class in it; the class may span several subgroups.</summary>
    private static List<Lesson> OneClass(string subject, string teacher, string room, string[]? subgroups = null)
    {
        subgroups ??= ["26ДО1д"];
        string[] padding = ["", "", ""];
        var width = subgroups.Length;

        var sheet = Sheet.FromRows(
            [
                ["РАСПИСАНИЕ УЧЕБНЫХ ЗАНЯТИЙ (30.11.2026 - 05.12.2026)"],
                [.. padding, .. Enumerable.Repeat("1 курс", width)],
                [.. padding, .. Enumerable.Repeat("Дошкольное образование", width)],
                [.. padding, .. Enumerable.Repeat("26ДО1д", width)],
                [.. padding, .. subgroups],
                ["Понедельник", "30 ноября 2026 г.", "1", subject],
                ["", "", "(08:00-09:25)", teacher],
                ["", "", "", room],
            ],
            // The class is one cell over all the subgroups.
            [new Area(6, 4, 6, 3 + width), new Area(7, 4, 7, 3 + width), new Area(8, 4, 8, 3 + width)]);

        return TimetableSheet.Parse(sheet).Lessons.ToList();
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
