namespace Paraplan.Parsers.Vsu.Discovery;

public static class Site
{
    public static readonly Uri Root = new("https://www.vsu.by/");

    /// <summary>The «Расписание занятий и экзаменов» page that links to every faculty schedule page.</summary>
    public static readonly Uri ScheduleIndex = new(Root, "studentam/raspisanie-zanyatij.html");

    /// <summary>The university's time zone: «today» and «past» are counted in it, wherever the parser runs.</summary>
    public static readonly TimeZoneInfo TimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Minsk");

    public static DateOnly Today(TimeProvider? time = null) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime((time ?? TimeProvider.System).GetUtcNow(), TimeZone).DateTime);

    public static bool Owns(Uri url) =>
        url.Host.Equals("www.vsu.by", StringComparison.OrdinalIgnoreCase) ||
        url.Host.Equals("vsu.by", StringComparison.OrdinalIgnoreCase);
}

/// <summary>A page does not look as expected — most likely the site layout has changed.</summary>
public sealed class LayoutChangedException(Uri page, string message) : Exception($"{page}: {message}")
{
    public Uri Page { get; } = page;
}
