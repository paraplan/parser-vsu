using Paraplan.Parsers.Vsu.Discovery;

namespace Paraplan.Parsers.Vsu.Tests.Discovery;

public class FacultyPageTests
{
    [Fact]
    public void Resolves_link_to_absolute_url()
    {
        var file = Parse("matematiki-i-it")[0];

        Assert.Equal("Расписание занятий с 30.11.-5.12.2026", file.Title);
        Assert.Equal("www.vsu.by", file.Url.Host);
        Assert.Equal(
            "/images/rasp/2026-2027/1sem/FMiIT/11.27/РасписаниеФМиИТ30.11.2026-05.12.2026.xlsx",
            Uri.UnescapeDataString(file.Url.AbsolutePath));
        Assert.Equal(StudyForm.FullTime, file.StudyForm);
        Assert.Equal(ScheduleKind.Classes, file.Kind);
    }

    [Fact]
    public void Takes_only_spreadsheets_from_content()
    {
        // The page has 12 links: 11 spreadsheets (.xlsx and .xls) and one PDF.
        // One more .xlsx link sits outside [itemprop=articleBody] and must not be picked up.
        var files = Parse("fakultet-gumanitarnogo-znaniya-i-kommunikacij");

        Assert.Equal(11, files.Count);
        Assert.DoesNotContain(files, f => f.Url.AbsolutePath.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(files, f => f.Url.AbsolutePath.Contains("decoy"));
        Assert.Contains(files, f => f.Url.AbsolutePath.EndsWith(".xls", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Detects_study_form_with_header_in_thead()
    {
        var files = Parse("pedagogicheskij-fakultet");

        Assert.Equal(8, files.Count(f => f.StudyForm == StudyForm.FullTime));
        Assert.Equal(5, files.Count(f => f.StudyForm == StudyForm.PartTime));
        Assert.DoesNotContain(files, f => f.StudyForm == StudyForm.Unknown);
    }

    [Fact]
    public void Detects_study_form_with_header_in_first_row()
    {
        var files = Parse("yuridicheskij");

        Assert.Equal(2, files.Count(f => f.StudyForm == StudyForm.FullTime));
        Assert.Equal(15, files.Count(f => f.StudyForm == StudyForm.PartTime));
    }

    [Fact]
    public void Classifies_every_file()
    {
        var files = Parse("yuridicheskij");

        Assert.Equal(7, files.Count(f => f.Kind == ScheduleKind.Classes));
        Assert.Equal(5, files.Count(f => f.Kind == ScheduleKind.Credits));
        Assert.Equal(5, files.Count(f => f.Kind == ScheduleKind.Exams));
    }

    [Fact]
    public void Throws_when_layout_changed()
    {
        var faculty = new Faculty("matematiki-i-it", "Факультет математики и информационных технологий");
        const string html = "<html><body><a href=\"/images/rasp/file.xlsx\">Расписание</a></body></html>";

        Assert.Throws<LayoutChangedException>(() => FacultyPage.Parse(faculty, html));
    }

    private static IReadOnlyList<ScheduleFile> Parse(string slug) =>
        FacultyPage.Parse(new Faculty(slug, slug), Fixture.Faculty(slug));
}
