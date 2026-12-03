using Paraplan.Parsers.Vsu.Discovery;
using Paraplan.Parsers.Vsu.Merging;
using Paraplan.Parsers.Vsu.Parsing;

namespace Paraplan.Parsers.Vsu.Tests.Merging;

public class MergerTests
{
    private static readonly DateTimeOffset Monday = new(2026, 11, 30, 9, 0, 0, TimeSpan.FromHours(3));

    [Fact]
    public void Weekly_change_beats_monthly_schedule()
    {
        // Real files of 23Пс1з: a schedule for 16.11–10.12 and a change for the week of 30.11–05.12.
        var month = Timetable("sotsialnoj-pedagogiki-i-psikhologii-23ps1z-month", Monday);
        var change = Timetable("sotsialnoj-pedagogiki-i-psikhologii-23ps1z-week-change", Monday);

        var merged = Merger.Merge([month, change]);

        // 3 December: the change moves in a credit test for three classes in a row.
        var december3 = merged.Days.Single(d => d.Group == "23Пс1з" && d.Date == new DateOnly(2026, 12, 3));
        Assert.Equal(change.File.Url, december3.Source);
        Assert.Equal(new[] { 5, 6, 7 }, december3.Lessons.Select(l => l.Number));
        Assert.All(december3.Lessons, l => Assert.Equal("Гендерная психология", l.Subject));

        // Outside the week the monthly schedule still applies.
        Assert.Equal(month.File.Url, merged.Days.Single(d => d.Group == "23Пс1з" && d.Date == new DateOnly(2026, 11, 17)).Source);

        Assert.Contains(merged.Decisions, d => d.Contains("23Пс1з") && d.Contains("narrower period"));
    }

    [Fact]
    public void Identical_files_merge_into_one_schedule()
    {
        // The Faculty of Pedagogy uploads the same part-time export under several names.
        var general = Timetable("pedagogicheskij-part-time-general", Monday);
        var named = Timetable("pedagogicheskij-part-time-23do2z", Monday.AddMinutes(1));

        var merged = Merger.Merge([general, named]);
        var alone = Merger.Merge([general]);

        Assert.Equal(alone.Days.Count, merged.Days.Count);
        Assert.Equal(alone.Days.Sum(d => d.Lessons.Count), merged.Days.Sum(d => d.Lessons.Count));
        Assert.Contains(merged.Decisions, d => d.Contains("are identical"));
    }

    [Fact]
    public void Newer_version_wins_for_the_same_period()
    {
        var older = Synthetic("old.xlsx", Monday, Lesson("Педагогика"));
        var newer = Synthetic("new.xlsx", Monday.AddDays(2), Lesson("Психология"));

        var day = Merger.Merge([older, newer]).Days.Single(d => d.Date == Day);

        Assert.Equal("Психология", Assert.Single(day.Lessons).Subject);
    }

    [Fact]
    public void Flags_files_it_cannot_tell_apart()
    {
        var first = Synthetic("first.xlsx", Monday, Lesson("Педагогика"));
        var second = Synthetic("second.xlsx", Monday.AddMinutes(5), Lesson("Психология"));

        Assert.Contains(Merger.Merge([first, second]).Decisions, d => d.Contains("AMBIGUOUS"));
    }

    [Fact]
    public void Day_without_classes_stays_empty()
    {
        var file = Synthetic("week.xlsx", Monday, Lesson("Педагогика"));

        var tuesday = Merger.Merge([file]).Days.Single(d => d.Date == Day.AddDays(1));

        Assert.Empty(tuesday.Lessons);
    }

    [Fact]
    public void Drops_session_entry_that_is_already_a_class()
    {
        var classes = Synthetic("week.xlsx", Monday, Lesson("Криминология", "Экз"));
        var exams = Session("exams.xlsx", Entry("Криминология", ["26ДО1д_1", "26ДО1д_2"]));

        var merged = Merger.Merge([classes, exams]);

        Assert.Empty(merged.Sessions);
        Assert.Contains(merged.Decisions, d => d.Contains("also in the class schedules"));
    }

    [Fact]
    public void Class_schedule_wins_a_conflict_and_says_so()
    {
        var classes = Synthetic("week.xlsx", Monday, Lesson("Международное частное право", "Экз"));
        var exams = Session("exams.xlsx", Entry("Спортивное право", ["26ДО1д_1", "26ДО1д_2"]));

        var merged = Merger.Merge([classes, exams]);

        Assert.Empty(merged.Sessions);
        Assert.Contains(merged.Decisions, d => d.Contains("«Спортивное право»") && d.Contains("the class schedule wins"));
    }

    [Fact]
    public void Keeps_session_entry_for_another_subgroup()
    {
        var classes = Synthetic("week.xlsx", Monday, Lesson("Иностранный язык", "ПЗ", ["26ДО1д_2"]));
        var exams = Session("exams.xlsx", Entry("Лыжный спорт", ["26ДО1д_1"]));

        Assert.Single(Merger.Merge([classes, exams]).Sessions);
    }

    [Fact]
    public void Keeps_one_copy_of_repeated_session_entries()
    {
        var first = Session("credits-1.xlsx", Entry("Арттерапия", ["26ДО1д_1"]));
        var second = Session("credits-2.xlsx", Entry("Арттерапия", ["26ДО1д_1"]));

        Assert.Single(Merger.Merge([first, second]).Sessions);
    }

    [Fact]
    public void Skips_the_past_when_asked()
    {
        var file = Synthetic("week.xlsx", Monday, Lesson("Педагогика"));
        var exams = Session("exams.xlsx", Entry("Арттерапия", ["26ДО1д_1"]));

        var merged = Merger.Merge([file, exams], from: Day.AddDays(2));

        Assert.All(merged.Days, d => Assert.True(d.Date >= Day.AddDays(2)));
        Assert.Empty(merged.Sessions); // The entry is on Monday.
        Assert.Contains(merged.Decisions, d => d.StartsWith("Skipped"));
    }

    // Helpers: one group, the week of 30.11–05.12.2026.

    private static readonly DateOnly Day = new(2026, 11, 30);
    private static readonly Group TestGroup = new("26ДО1д", StudyForm.FullTime, 1, "Дошкольное образование", ["26ДО1д_1", "26ДО1д_2"]);
    private static readonly Faculty Pedagogy = new("pedagogicheskij-fakultet", "Педагогический факультет");

    private static ParsedFile Timetable(string fixture, DateTimeOffset published) =>
        new(File(fixture + ".xlsx", ScheduleKind.Classes), fixture, published,
            TimetableSheet.Parse(Sheet.Load(Fixture.Timetable(fixture))), null, [], null);

    private static ParsedFile Synthetic(string name, DateTimeOffset published, params Lesson[] lessons) =>
        new(File(name, ScheduleKind.Classes), name, published,
            new Timetable("Педагогический", StudyForm.FullTime, Day, Day.AddDays(5), [TestGroup], lessons), null, [], null);

    private static ParsedFile Session(string name, params Assessment[] entries) =>
        new(File(name, ScheduleKind.Exams), name, Monday, null,
            new AssessmentSchedule("Педагогический", StudyForm.FullTime, AssessmentKind.Exam, "РАСПИСАНИЕ ЭКЗАМЕНОВ", [TestGroup], entries),
            [], null);

    private static Lesson Lesson(string subject, string? type = "Лек", IReadOnlyList<string>? subgroups = null) =>
        new("26ДО1д", subgroups ?? ["26ДО1д_1", "26ДО1д_2"], Day, 1, new TimeOnly(8, 0), new TimeOnly(9, 25),
            subject, type, "Слепцова Л. Ю.", "ауд. 210 (ПФ)");

    private static Assessment Entry(string subject, IReadOnlyList<string> subgroups) =>
        new("26ДО1д", subgroups, Day, new TimeOnly(8, 0), subject, false, ["Слепцова Л. Ю."], "ауд. 210 (ПФ)", null);

    private static ScheduleFile File(string name, ScheduleKind kind) =>
        new(Pedagogy, name, new Uri($"https://www.vsu.by/images/rasp/{name}"), kind);
}
