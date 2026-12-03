using System.Text.Json;
using Paraplan.Parsers.Vsu.Discovery;
using Paraplan.Parsers.Vsu.Parsing;

namespace Paraplan.Parsers.Vsu.Tests.Reporting;

public class ReportTests
{
    private static readonly Faculty Pedagogy = new("pedagogicheskij-fakultet", "Педагогический факультет");

    private static readonly ScheduleFile File = new(
        Pedagogy,
        "Расписание занятий 1 курса с 30.11.-5.12.26",
        new Uri("https://www.vsu.by/images/rasp/2026-2027/1sem/PF/11.27/1.xlsx"),
        StudyForm.FullTime,
        ScheduleKind.Classes);

    [Fact]
    public void Writes_header_and_parsed_data()
    {
        var timetable = TimetableSheet.Parse(Sheet.Load(Fixture.Timetable("pedagogicheskij-full-time-1")));
        var json = Parse(new ParsedFile(File, "ab12", timetable, null, [], Error: null));

        Assert.Equal(Report.SchemaVersion, json.GetProperty("schemaVersion").GetInt32());

        var file = json.GetProperty("files")[0];
        Assert.Equal("pedagogicheskij-fakultet", file.GetProperty("faculty").GetString());
        Assert.Equal("Педагогический факультет", file.GetProperty("facultyName").GetString());
        Assert.Equal("FullTime", file.GetProperty("studyForm").GetString());
        Assert.Equal("Classes", file.GetProperty("kind").GetString());
        Assert.Equal("ab12", file.GetProperty("sha256").GetString());
        Assert.False(file.TryGetProperty("error", out _));
        Assert.False(file.TryGetProperty("problems", out _));

        var lesson = file.GetProperty("timetable").GetProperty("lessons")[0];
        Assert.Equal("2026-11-30", lesson.GetProperty("date").GetString());
        Assert.Equal("08:00:00", lesson.GetProperty("start").GetString());
        Assert.Equal("Дошкольная педагогика", lesson.GetProperty("subject").GetString());
    }

    [Fact]
    public void Keeps_files_that_failed_to_parse()
    {
        var json = Parse(new ParsedFile(File, "ab12", null, null, [], "Unexpected timetable layout: …"));

        var file = json.GetProperty("files")[0];
        Assert.Equal("Unexpected timetable layout: …", file.GetProperty("error").GetString());
        Assert.False(file.TryGetProperty("timetable", out _));
    }

    private static JsonElement Parse(ParsedFile file) =>
        JsonDocument.Parse(Report.ToJson([file], DateTimeOffset.UnixEpoch)).RootElement;
}
