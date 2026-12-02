namespace Paraplan.Parsers.Vsu.Discovery;

/// <param name="Slug">Stable faculty identifier, taken from its URL: /universitet/fakultety/{slug}/raspisanie.html.</param>
/// <param name="Name">Faculty name as shown on the site.</param>
public sealed record Faculty(string Slug, string Name)
{
    public Uri SchedulePage => new(Site.Root, $"universitet/fakultety/{Slug}/raspisanie.html");
}
