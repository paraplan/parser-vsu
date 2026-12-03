using System.Text.Json;
using Paraplan.Parsers.Vsu.Discovery;
using Paraplan.Parsers.Vsu.Merging;
using Paraplan.Parsers.Vsu.Parsing;

namespace Paraplan.Parsers.Vsu.Tests.Reporting;

public class ReportTests
{
    private static readonly ScheduleFile Schedule = new(
        new Faculty("pedagogicheskij-fakultet", "Педагогический факультет"),
        "Расписание занятий 1 курса с 30.11.-5.12.26",
        new Uri("https://www.vsu.by/images/rasp/2026-2027/1sem/PF/11.27/1.xlsx"),
        ScheduleKind.Classes);

    private static readonly DateTimeOffset Published = new(2026, 11, 27, 17, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Writes_header_files_and_merged_schedule()
    {
        var timetable = TimetableSheet.Parse(Sheet.Load(Fixture.Timetable("pedagogicheskij-full-time-1")));
        var file = new ParsedFile(Schedule, "ab12", Published, timetable, null, [], Error: null);
        var from = new DateOnly(2026, 12, 1);
        var json = Parse([file], Merger.Merge([file], from), from);

        Assert.Equal(Report.SchemaVersion, json.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("2026-12-01", json.GetProperty("from").GetString());

        var written = json.GetProperty("files")[0];
        Assert.Equal("pedagogicheskij-fakultet", written.GetProperty("faculty").GetString());
        Assert.Equal("Classes", written.GetProperty("kind").GetString());
        Assert.Equal("ab12", written.GetProperty("sha256").GetString());
        Assert.Equal(121, written.GetProperty("lessons").GetInt32());
        Assert.False(written.TryGetProperty("error", out _));

        var group = json.GetProperty("groups")[0];
        Assert.Equal("FullTime", group.GetProperty("studyForm").GetString());

        var day = json.GetProperty("days")[0];
        Assert.Equal(Schedule.Url.AbsoluteUri, day.GetProperty("source").GetString());
        var lesson = day.GetProperty("lessons")[0];
        Assert.Equal("08:00", lesson.GetProperty("start").GetString());
        Assert.Equal("09:25", lesson.GetProperty("end").GetString());

        // Decisions are structured, with the same words people read in the log.
        var decision = Assert.Single(json.GetProperty("decisions").EnumerateArray());
        Assert.Equal("pastSkipped", decision.GetProperty("decision").GetString());
        Assert.Equal("2026-12-01", decision.GetProperty("before").GetString());
        Assert.StartsWith("Skipped", decision.GetProperty("text").GetString());
    }

    [Fact]
    public void Includes_files_that_failed_to_parse()
    {
        var file = new ParsedFile(Schedule, "ab12", Published, null, null, [], "Unexpected timetable layout: …");
        var json = Parse([file], Merger.Merge([]), from: null);

        var written = json.GetProperty("files")[0];
        Assert.Equal("Unexpected timetable layout: …", written.GetProperty("error").GetString());
        Assert.False(written.TryGetProperty("lessons", out _));
        Assert.False(json.TryGetProperty("from", out _));
    }

    private static JsonElement Parse(IReadOnlyList<ParsedFile> files, MergedSchedule merged, DateOnly? from) =>
        JsonDocument.Parse(Report.ToJson(files, merged, from, DateTimeOffset.UnixEpoch)).RootElement;
}
