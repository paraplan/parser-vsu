namespace Paraplan.Parsers.Vsu.Discovery;

/// <summary>A faculty, or another part of the university that publishes schedules on a page of its own.</summary>
/// <param name="Slug">Stable identifier, taken from the faculty URL: /universitet/fakultety/{slug}/raspisanie.html.</param>
/// <param name="Name">Name as shown on the site.</param>
/// <param name="SchedulePage">The page that links to its schedule files.</param>
public sealed record Faculty(string Slug, string Name, Uri SchedulePage)
{
    public Faculty(string slug, string name)
        : this(slug, name, new Uri(Site.Root, $"universitet/fakultety/{slug}/raspisanie.html"))
    {
    }

    /// <summary>
    /// Master's programmes. Not a faculty and not on the faculty list, but their schedules are published
    /// the same way, on a page of their own.
    /// </summary>
    public static readonly Faculty Masters = new(
        "magistratura", "Магистратура", new Uri(Site.Root, "magistrantam-i-aspirantam/magistrantam/raspisanie.html"));

    /// <summary>A faculty known by its slug and name only, as the manifest stores it.</summary>
    public static Faculty Of(string slug, string name) => slug == Masters.Slug ? Masters : new Faculty(slug, name);
}
