namespace Paraplan.Parsers.Vsu.Tests;

/// <summary>Saved copies of site pages, see <c>Fixtures/</c>.</summary>
internal static class Fixture
{
    public static string Index() => Read("index.html");

    public static string Faculty(string slug) => Read("faculties", $"{slug}.html");

    /// <summary>Path to a real timetable file from the site, see <c>Fixtures/timetables/</c>.</summary>
    public static string Timetable(string name) => PathOf("timetables", $"{name}.xlsx");

    /// <summary>Path to a real credit, exam or defense schedule from the site, see <c>Fixtures/assessments/</c>.</summary>
    public static string Assessment(string name, string extension = ".xlsx") => PathOf("assessments", name + extension);

    private static string Read(params string[] path) => File.ReadAllText(PathOf(path));

    private static string PathOf(params string[] path) => Path.Combine([AppContext.BaseDirectory, "Fixtures", .. path]);
}
