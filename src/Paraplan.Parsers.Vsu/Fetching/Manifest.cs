using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Paraplan.Parsers.Vsu.Discovery;

namespace Paraplan.Parsers.Vsu.Fetching;

/// <summary>
/// What we know about every file URL we have seen: its ETag for conditional requests
/// and the history of its content hashes. Stored as JSON next to the archive.
/// </summary>
public sealed class Manifest
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // Keep Cyrillic readable.
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _path;
    private readonly SortedDictionary<string, ManifestEntry> _entries;

    private Manifest(string path, SortedDictionary<string, ManifestEntry> entries) =>
        (_path, _entries) = (path, entries);

    public static Manifest Load(string path) =>
        new(path, File.Exists(path)
            ? JsonSerializer.Deserialize<SortedDictionary<string, ManifestEntry>>(File.ReadAllText(path), Json) ?? new()
            : new());

    public ManifestEntry? Find(Uri url) => _entries.GetValueOrDefault(url.AbsoluteUri);

    /// <summary>
    /// Files seen in the most recent online run, described as they were then, with their current content hash.
    /// A run takes minutes, so the run is everything seen within an hour of the latest sighting.
    /// </summary>
    public IReadOnlyList<(ScheduleFile File, string Sha256, DateTimeOffset Published)> LatestRun()
    {
        if (_entries.Count == 0)
            return [];

        var cutoff = _entries.Values.Max(e => e.LastSeen) - TimeSpan.FromHours(1);
        return _entries
            .Where(e => e.Value.LastSeen >= cutoff && e.Value.Latest is not null)
            .Select(e => (ToFile(e.Key, e.Value), e.Value.Latest!, e.Value.Published))
            .ToList();
    }

    private static ScheduleFile ToFile(string url, ManifestEntry entry) => new(
        new Faculty(entry.Faculty, entry.FacultyName.Length > 0 ? entry.FacultyName : entry.Faculty),
        entry.Title,
        new Uri(url),
        entry.Kind);

    /// <summary>Records that <paramref name="file"/> was downloaded, with its current ETag, Last-Modified and content hash.</summary>
    public void Record(ScheduleFile file, string? etag, DateTimeOffset? lastModified, string sha256, DateTimeOffset now)
    {
        var entry = Touch(file, now);
        entry.ETag = etag;
        entry.LastModified = lastModified;
        if (entry.History.LastOrDefault() != sha256)
        {
            entry.History.Add(sha256);
            entry.UpdatedAt = now;
        }
    }

    /// <summary>Records that <paramref name="file"/> is still on the site, without new content.</summary>
    public ManifestEntry Touch(ScheduleFile file, DateTimeOffset now)
    {
        var key = file.Url.AbsoluteUri;
        if (!_entries.TryGetValue(key, out var entry))
            _entries[key] = entry = new ManifestEntry { FirstSeen = now };

        entry.Faculty = file.Faculty.Slug;
        entry.FacultyName = file.Faculty.Name;
        entry.Title = file.Title;
        entry.Kind = file.Kind;
        entry.LastSeen = now;
        return entry;
    }

    /// <summary>Writes the manifest atomically: a crash mid-write never leaves a broken file.</summary>
    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
        var temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(_entries, Json));
        File.Move(temp, _path, overwrite: true);
    }
}

public sealed class ManifestEntry
{
    public string Faculty { get; set; } = "";
    public string FacultyName { get; set; } = "";
    public string Title { get; set; } = "";
    public ScheduleKind Kind { get; set; }
    public string? ETag { get; set; }

    /// <summary>When the file was last changed on the server, from its <c>Last-Modified</c> header.</summary>
    public DateTimeOffset? LastModified { get; set; }

    public DateTimeOffset FirstSeen { get; set; }
    public DateTimeOffset LastSeen { get; set; }

    /// <summary>When the current version appeared; unset in manifests written before it was tracked.</summary>
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>SHA-256 of every distinct version, oldest first.</summary>
    public List<string> History { get; set; } = [];

    /// <summary>SHA-256 of the current version.</summary>
    [JsonIgnore]
    public string? Latest => History.LastOrDefault();

    /// <summary>
    /// When the current version was published: the server's date if it gave one, otherwise when we first saw the version.
    /// Ours can be weeks late: a file uploaded in October is "new" to a fresh archive in December.
    /// </summary>
    [JsonIgnore]
    public DateTimeOffset Published => LastModified ?? (UpdatedAt != default ? UpdatedAt : FirstSeen);
}
