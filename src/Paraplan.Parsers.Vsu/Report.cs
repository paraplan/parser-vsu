using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Paraplan.Parsers.Vsu.Discovery;
using Paraplan.Parsers.Vsu.Parsing;

namespace Paraplan.Parsers.Vsu;

/// <summary>One file and what it parsed into: a timetable or an assessment schedule.</summary>
/// <param name="Problems">Plausibility problems; empty when the data looks right.</param>
public sealed record ParsedFile(
    ScheduleFile File,
    Timetable? Timetable,
    AssessmentSchedule? Assessments,
    IReadOnlyList<string> Problems);

/// <summary>Writes parsed data as JSON: for review, CI artifacts and, later, the backend contract.</summary>
internal static class Report
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // Keep Cyrillic readable.
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    public static void Write(FileInfo output, IReadOnlyList<ParsedFile> files)
    {
        output.Directory?.Create();

        var report = new
        {
            GeneratedAt = DateTimeOffset.UtcNow,
            Files = files.Select(f => new
            {
                Faculty = f.File.Faculty.Slug,
                FacultyName = f.File.Faculty.Name,
                f.File.Title,
                f.File.Url,
                f.File.StudyForm,
                f.File.Kind,
                f.Timetable,
                f.Assessments,
                Problems = f.Problems.Count > 0 ? f.Problems : null,
            }),
        };

        using var stream = output.Create();
        JsonSerializer.Serialize(stream, report, Json);
    }
}
