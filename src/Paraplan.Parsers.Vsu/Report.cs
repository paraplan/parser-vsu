using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Paraplan.Parsers.Vsu.Discovery;
using Paraplan.Parsers.Vsu.Parsing;

namespace Paraplan.Parsers.Vsu;

/// <summary>One schedule file and what became of it: parsed data, or the reason it could not be parsed.</summary>
/// <param name="Sha256">Content hash: the file is <c>raw/objects/{first two chars}/{hash}.xlsx</c>.</param>
/// <param name="Problems">Plausibility problems; empty when the data looks right.</param>
/// <param name="Error">Why the file could not be parsed; null when it was.</param>
public sealed record ParsedFile(
    ScheduleFile File,
    string Sha256,
    Timetable? Timetable,
    AssessmentSchedule? Assessments,
    IReadOnlyList<string> Problems,
    string? Error);

/// <summary>Writes parsed data as JSON: for review, CI artifacts and, later, the backend contract.</summary>
public static class Report
{
    /// <summary>Bump when the JSON shape changes in a way readers have to know about.</summary>
    public const int SchemaVersion = 2;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // Keep Cyrillic readable.
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(), new TimeConverter() },
    };

    public static void Write(FileInfo output, IReadOnlyList<ParsedFile> files)
    {
        output.Directory?.Create();
        File.WriteAllText(output.FullName, ToJson(files, DateTimeOffset.UtcNow));
    }

    public static string ToJson(IReadOnlyList<ParsedFile> files, DateTimeOffset generatedAt) =>
        JsonSerializer.Serialize(new
        {
            SchemaVersion,
            Parser = $"parser-vsu {Banner.Version}",
            GeneratedAt = generatedAt,
            Files = files.Select(f => new
            {
                // Where the file was published; the parsed data names its own faculty and form of study.
                Source = new
                {
                    Faculty = f.File.Faculty.Slug,
                    FacultyName = f.File.Faculty.Name,
                    f.File.Title,
                    f.File.Url,
                    f.File.Kind,
                    f.Sha256,
                },
                f.Error,
                Problems = f.Problems.Count > 0 ? f.Problems : null,
                f.Timetable,
                f.Assessments,
            }),
        }, Json);

    /// <summary>«09:25», 24-hour, without seconds.</summary>
    private sealed class TimeConverter : JsonConverter<TimeOnly>
    {
        public override TimeOnly Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            TimeOnly.ParseExact(reader.GetString()!, "HH:mm", CultureInfo.InvariantCulture);

        public override void Write(Utf8JsonWriter writer, TimeOnly value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString("HH:mm", CultureInfo.InvariantCulture));
    }
}
