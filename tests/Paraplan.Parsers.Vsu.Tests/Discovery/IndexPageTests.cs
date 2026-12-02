using Paraplan.Parsers.Vsu.Discovery;

namespace Paraplan.Parsers.Vsu.Tests.Discovery;

public class IndexPageTests
{
    [Fact]
    public void Finds_every_faculty_once_ignoring_menu_links()
    {
        string[] expected =
        [
            "matematiki-i-it",
            "obucheniya-inostrannykh-grazhdan",
            "biologicheskij",
            "pedagogicheskij-fakultet",
            "sotsialnoj-pedagogiki-i-psikhologii",
            "fizicheskoj-kultury-i-sporta",
            "fakultet-gumanitarnogo-znaniya-i-kommunikacij",
            "khudozhestvenno-graficheskij",
            "yuridicheskij",
        ];

        Assert.Equal(expected, IndexPage.Parse(Fixture.Index()).Select(f => f.Slug));
    }

    [Fact]
    public void Takes_name_from_link_text()
    {
        var faculty = IndexPage.Parse(Fixture.Index()).Single(f => f.Slug == "matematiki-i-it");

        Assert.Equal("Факультет математики и информационных технологий", faculty.Name);
        Assert.Equal(
            "https://www.vsu.by/universitet/fakultety/matematiki-i-it/raspisanie.html",
            faculty.SchedulePage.AbsoluteUri);
    }

    [Fact]
    public void Throws_when_layout_changed()
    {
        const string html = "<html><body><a href=\"/universitet/fakultety/matematiki-i-it.html\">ФМиИТ</a></body></html>";

        Assert.Throws<LayoutChangedException>(() => IndexPage.Parse(html));
    }
}
