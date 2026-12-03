namespace Paraplan.Parsers.Vsu.Discovery;

public static class Site
{
    public static readonly Uri Root = new("https://www.vsu.by/");

    /// <summary>The «Расписание занятий и экзаменов» page that links to every faculty schedule page.</summary>
    public static readonly Uri ScheduleIndex = new(Root, "studentam/raspisanie-zanyatij.html");

    public static bool Owns(Uri url) =>
        url.Host.Equals("www.vsu.by", StringComparison.OrdinalIgnoreCase) ||
        url.Host.Equals("vsu.by", StringComparison.OrdinalIgnoreCase);
}

/// <summary>A page does not look as expected — most likely the site layout has changed.</summary>
public sealed class LayoutChangedException(Uri page, string message) : Exception($"{page}: {message}")
{
    public Uri Page { get; } = page;
}
