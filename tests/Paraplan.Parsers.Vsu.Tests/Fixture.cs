namespace Paraplan.Parsers.Vsu.Tests;

/// <summary>Saved copies of site pages, see <c>Fixtures/</c>.</summary>
internal static class Fixture
{
    public static string Index() => Read("index.html");

    public static string Faculty(string slug) => Read("faculties", $"{slug}.html");

    private static string Read(params string[] path) =>
        File.ReadAllText(Path.Combine([AppContext.BaseDirectory, "Fixtures", .. path]));
}
