namespace Paraplan.Parsers.Vsu.Parsing;

/// <summary>
/// The lines above a schedule table that describe the whole file:
/// <code>
/// Факультет: Педагогический
/// Дневная форма получения образования
/// </code>
/// </summary>
/// <param name="Faculty">
/// As written after «Факультет:», e.g. «Педагогический»; the English schedules name it in full;
/// master's schedules say «Магистратура» instead.
/// </param>
internal sealed record FileHeader(string? Faculty, StudyForm StudyForm)
{
    /// <summary>Reads column A above <paramref name="tableRow"/>.</summary>
    public static FileHeader Read(Sheet sheet, int tableRow)
    {
        string? faculty = null;
        var studyForm = StudyForm.Unknown;

        for (var row = 1; row < tableRow; row++)
        {
            var text = sheet[row, 1];
            if (text.StartsWith("Факультет:", StringComparison.OrdinalIgnoreCase))
                faculty = Text.Label(text["Факультет:".Length..]);
            else if (text.StartsWith("The faculty", StringComparison.OrdinalIgnoreCase) ||
                     text.Equals("Магистратура", StringComparison.OrdinalIgnoreCase))
                faculty = Text.Label(text);
            else if (text.Contains("форма получения образования", StringComparison.OrdinalIgnoreCase) ||
                     text.EndsWith("education", StringComparison.OrdinalIgnoreCase))
                studyForm = StudyForms.FromHeader(text);
        }

        return new FileHeader(faculty, studyForm);
    }
}
