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

    /// <summary>Records that <paramref name="file"/> was downloaded, with its current ETag and content hash.</summary>
    public void Record(ScheduleFile file, string? etag, string sha256, DateTimeOffset now)
    {
        var entry = Touch(file, now);
        entry.ETag = etag;
        if (entry.History.LastOrDefault() != sha256)
            entry.History.Add(sha256);
    }

    /// <summary>Records that <paramref name="file"/> is still on the site, without new content.</summary>
    public ManifestEntry Touch(ScheduleFile file, DateTimeOffset now)
    {
        var key = file.Url.AbsoluteUri;
        if (!_entries.TryGetValue(key, out var entry))
            _entries[key] = entry = new ManifestEntry { FirstSeen = now };

        entry.Faculty = file.Faculty.Slug;
        entry.Title = file.Title;
        entry.StudyForm = file.StudyForm;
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
    public string Title { get; set; } = "";
    public StudyForm StudyForm { get; set; }
    public ScheduleKind Kind { get; set; }
    public string? ETag { get; set; }
    public DateTimeOffset FirstSeen { get; set; }
    public DateTimeOffset LastSeen { get; set; }

    /// <summary>SHA-256 of every distinct version, oldest first.</summary>
    public List<string> History { get; set; } = [];

    /// <summary>SHA-256 of the current version.</summary>
    [JsonIgnore]
    public string? Latest => History.LastOrDefault();
}
