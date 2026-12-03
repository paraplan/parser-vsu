using System.Globalization;
using System.Text.RegularExpressions;

namespace Paraplan.Parsers.Vsu.Parsing;

/// <summary>Parses a weekly class schedule sheet. Every VSU faculty exports it from the same system.</summary>
/// <remarks>
/// <code>
///  9  РАСПИСАНИЕ УЧЕБНЫХ ЗАНЯТИЙ (30.11.2026 - 05.12.2026)       ← week ("SCHEDULE (…)" in English)
/// 11                         D: 1 курс        F: 1 курс           ← course
/// 12                         D: Дошкольное …  F: Музыкальное …    ← specialty
/// 13                         D: 26ДО1д        F: 26МО1д           ← group, merged over its subgroups
/// 14                         D: 26ДО1д_1  E: 26ДО1д_2  F: …       ← subgroup: one per column
/// 16  A: Понедельник  B: 30 ноября 2026 г.  C: 1           D: Дошкольная педагогика (Лек)
/// 17                                        C: (08:00-09:25) D: Слепцова Л. Ю.
/// 18                                                         D: ауд. 210 (ПФ)
/// </code>
/// A class takes three rows: subject with its type, teacher, room. A cell merged over several
/// subgroup columns is one class for all of them, possibly across groups.
/// Rows are found by content rather than by fixed numbers, so shifted headers do not break parsing.
/// The header is anchored on the course row: group names do not always follow a pattern
/// (master's groups are «Психология», «Биология_1», «Психология_Дист2»).
/// </remarks>
public static partial class TimetableSheet
{
    private const int DateColumn = 2;
    private const int NumberColumn = 3;
    private const int FirstGroupColumn = 4;

    /// <summary>Whether the sheet looks like a class schedule: a title with a week, «РАСПИСАНИЕ … (30.11.2026 - 05.12.2026)».</summary>
    public static bool Fits(Sheet sheet) =>
        sheet.FindRow(1, row => Title().IsMatch(sheet[row, 1]) && Week().IsMatch(sheet[row, 1])) is not null;

    public static Timetable Parse(Sheet sheet)
    {
        var titleRow = sheet.FindRow(1, row => Title().IsMatch(sheet[row, 1]))
            ?? throw Invalid("Title row («РАСПИСАНИЕ …» / «SCHEDULE …») not found.");

        var week = Week().Match(sheet[titleRow, 1]);
        if (!week.Success)
            throw Invalid($"Week not found in «{sheet[titleRow, 1]}».");

        var courseRow = sheet.FindRow(titleRow + 1, row => GroupColumns(sheet).Any(c => Course().IsMatch(sheet[row, c])))
            ?? throw Invalid("Course row («1 курс» / «1 year») not found.");

        var header = FileHeader.Read(sheet, titleRow);
        var (groups, slots) = GroupHeader.Read(
            sheet, FirstGroupColumn, courseRow, courseRow + 1, courseRow + 2, courseRow + 3, header.StudyForm);
        var lessons = ReadLessons(sheet, courseRow + 4, slots);

        return new Timetable(
            header.Faculty,
            header.StudyForm,
            ParseDay(week.Groups["from"].Value),
            ParseDay(week.Groups["to"].Value),
            groups,
            lessons);
    }

    private static List<Lesson> ReadLessons(Sheet sheet, int firstRow, SortedDictionary<int, Slot> slots)
    {
        var lessons = new List<Lesson>();
        DateOnly? date = null;

        for (var row = firstRow; row <= sheet.RowCount; row++)
        {
            date = Dates.Read(sheet, row, DateColumn) ?? date;

            if (!sheet.IsAnchor(row, NumberColumn) ||
                !int.TryParse(sheet[row, NumberColumn], NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                continue;
            }

            if (date is not { } day)
                throw Invalid($"Row {row}: class number before any date.");

            var time = Time().Match(sheet[row + 1, NumberColumn]);
            if (!time.Success)
                throw Invalid($"Row {row + 1}: time not found in «{sheet[row + 1, NumberColumn]}».");

            var start = TimeOnly.Parse(time.Groups["start"].Value, CultureInfo.InvariantCulture);
            var end = TimeOnly.Parse(time.Groups["end"].Value, CultureInfo.InvariantCulture);

            foreach (var column in slots.Keys)
            {
                var text = sheet[row, column];
                if (text.Length == 0 || !sheet.IsAnchor(row, column))
                    continue;

                var (subject, type) = SplitType(text);
                var teacher = NullIfEmpty(Text.People(sheet[row + 1, column]));
                var room = NullIfEmpty(Text.Clean(sheet[row + 2, column]));
                foreach (var (group, subgroups) in GroupHeader.Attendees(slots, sheet.AreaOf(row, column)))
                    lessons.Add(new Lesson(group, subgroups, day, number, start, end, subject, type, teacher, room));
            }
        }

        return lessons;
    }

    /// <summary>«Педагогика (Лек)» → («Педагогика», «Лек»). Parentheses with a dot belong to the subject: «Физ.культура(спец.группа)».</summary>
    private static (string Subject, string? Type) SplitType(string text) =>
        SubjectWithType().Match(text) is { Success: true } match
            ? (Text.Clean(match.Groups["subject"].Value), Text.Clean(match.Groups["type"].Value))
            : (Text.Clean(text), null);

    /// <summary>A date in the title: «30.11.2026».</summary>
    private static DateOnly ParseDay(string text) =>
        Dates.Parse(text) ?? throw Invalid($"No such date: «{text}».");

    private static IEnumerable<int> GroupColumns(Sheet sheet) =>
        Enumerable.Range(FirstGroupColumn, Math.Max(0, sheet.ColumnCount - FirstGroupColumn + 1));

    private static string? NullIfEmpty(string text) => text.Length == 0 ? null : text;

    private static InvalidDataException Invalid(string message) => new($"Unexpected timetable layout: {message}");

    [GeneratedRegex(@"^(РАСПИСАНИЕ|SCHEDULE)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Title();

    [GeneratedRegex(@"(?<from>\d{2}\.\d{2}\.\d{4})\s*[-–—]\s*(?<to>\d{2}\.\d{2}\.\d{4})")]
    private static partial Regex Week();

    [GeneratedRegex(@"^\d+\s*(курс|year)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Course();

    // «08:00-09:25»; only real times, so «25:00» is reported as a layout problem and not thrown deep inside parsing.
    [GeneratedRegex(@"(?<!\d)(?<start>(?:[01]?\d|2[0-3]):[0-5]\d)\s*[-–—]\s*(?<!\d)(?<end>(?:[01]?\d|2[0-3]):[0-5]\d)(?!\d)")]
    private static partial Regex Time();

    [GeneratedRegex(@"^(?<subject>.*?)\s*\((?<type>[^().]+)\)$")]
    private static partial Regex SubjectWithType();
}
