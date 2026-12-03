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
/// </remarks>
public static partial class TimetableSheet
{
    private const int DateColumn = 2;
    private const int NumberColumn = 3;
    private const int FirstGroupColumn = 4;

    public static Timetable Parse(Sheet sheet)
    {
        var titleRow = FindRow(sheet, 1, row => Title().IsMatch(sheet[row, 1]))
            ?? throw Invalid("Title row («РАСПИСАНИЕ …» / «SCHEDULE …») not found.");

        var week = Week().Match(sheet[titleRow, 1]);
        if (!week.Success)
            throw Invalid($"Week not found in «{sheet[titleRow, 1]}».");

        var subgroupRow = FindRow(sheet, titleRow + 1, row => GroupColumns(sheet).Any(c => Subgroup().IsMatch(sheet[row, c])))
            ?? throw Invalid("Subgroup row («…_1», «…_2») not found.");

        var (groups, columns) = ReadGroups(sheet, subgroupRow);
        var lessons = ReadLessons(sheet, subgroupRow + 1, columns);

        return new Timetable(ParseDay(week.Groups["from"].Value), ParseDay(week.Groups["to"].Value), groups, lessons);
    }

    private static (List<Group> Groups, SortedDictionary<int, Column> Columns) ReadGroups(Sheet sheet, int subgroupRow)
    {
        var columns = new SortedDictionary<int, Column>();
        var headers = new List<(string Name, int Course, string Specialty)>();
        var subgroups = new Dictionary<string, List<string>>();

        foreach (var column in GroupColumns(sheet))
        {
            var subgroup = sheet[subgroupRow, column];
            if (subgroup.Length == 0)
                continue;

            var name = sheet[subgroupRow - 1, column];
            columns[column] = new Column(name, subgroup);

            if (!subgroups.TryGetValue(name, out var list))
            {
                subgroups[name] = list = [];
                headers.Add((name, CourseOf(sheet[subgroupRow - 3, column]), sheet[subgroupRow - 2, column]));
            }

            list.Add(subgroup);
        }

        var groups = headers.Select(h => new Group(h.Name, h.Course, h.Specialty, subgroups[h.Name])).ToList();
        return (groups, columns);
    }

    private static List<Lesson> ReadLessons(Sheet sheet, int firstRow, SortedDictionary<int, Column> columns)
    {
        var lessons = new List<Lesson>();
        DateOnly? date = null;

        for (var row = firstRow; row <= sheet.RowCount; row++)
        {
            date = ParseDate(sheet[row, DateColumn]) ?? date;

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

            foreach (var column in columns.Keys)
            {
                var text = sheet[row, column];
                if (text.Length == 0 || !sheet.IsAnchor(row, column))
                    continue;

                var (subject, type) = SplitType(text);
                var teacher = NullIfEmpty(sheet[row + 1, column]);
                var room = NullIfEmpty(sheet[row + 2, column]);
                var area = sheet.AreaOf(row, column);

                var attendees = columns
                    .Where(c => c.Key >= area.Left && c.Key <= area.Right)
                    .GroupBy(c => c.Value.Group, c => c.Value.Subgroup);

                foreach (var group in attendees)
                    lessons.Add(new Lesson(group.Key, group.ToList(), day, number, start, end, subject, type, teacher, room));
            }
        }

        return lessons;
    }

    /// <summary>«Педагогика (Лек)» → («Педагогика», «Лек»). Parentheses with a dot belong to the subject: «Физ.культура(спец.группа)».</summary>
    private static (string Subject, string? Type) SplitType(string text) =>
        SubjectWithType().Match(text) is { Success: true } match
            ? (match.Groups["subject"].Value, match.Groups["type"].Value)
            : (text, null);

    /// <summary>«30 ноября 2026 г.» or «November 30, 2026».</summary>
    private static DateOnly? ParseDate(string text)
    {
        if (RussianDate().Match(text) is { Success: true } ru && Months.TryGetValue(ru.Groups["month"].Value, out var month))
            return new DateOnly(int.Parse(ru.Groups["year"].Value), month, int.Parse(ru.Groups["day"].Value));

        if (EnglishDate().Match(text) is { Success: true } en && Months.TryGetValue(en.Groups["month"].Value, out month))
            return new DateOnly(int.Parse(en.Groups["year"].Value), month, int.Parse(en.Groups["day"].Value));

        return null;
    }

    private static DateOnly ParseDay(string text) =>
        DateOnly.ParseExact(text, "dd.MM.yyyy", CultureInfo.InvariantCulture);

    /// <summary>«1 курс» or «1 year» → 1.</summary>
    private static int CourseOf(string text) =>
        Digits().Match(text) is { Success: true } match ? int.Parse(match.Value) : 0;

    private static IEnumerable<int> GroupColumns(Sheet sheet) =>
        Enumerable.Range(FirstGroupColumn, Math.Max(0, sheet.ColumnCount - FirstGroupColumn + 1));

    private static int? FindRow(Sheet sheet, int from, Func<int, bool> match)
    {
        for (var row = from; row <= sheet.RowCount; row++)
        {
            if (match(row))
                return row;
        }

        return null;
    }

    private static string? NullIfEmpty(string text) => text.Length == 0 ? null : text;

    private static InvalidDataException Invalid(string message) => new($"Unexpected timetable layout: {message}");

    private sealed record Column(string Group, string Subgroup);

    private static readonly Dictionary<string, int> Months = new(StringComparer.OrdinalIgnoreCase)
    {
        ["января"] = 1, ["февраля"] = 2, ["марта"] = 3, ["апреля"] = 4, ["мая"] = 5, ["июня"] = 6,
        ["июля"] = 7, ["августа"] = 8, ["сентября"] = 9, ["октября"] = 10, ["ноября"] = 11, ["декабря"] = 12,
        ["January"] = 1, ["February"] = 2, ["March"] = 3, ["April"] = 4, ["May"] = 5, ["June"] = 6,
        ["July"] = 7, ["August"] = 8, ["September"] = 9, ["October"] = 10, ["November"] = 11, ["December"] = 12,
    };

    [GeneratedRegex(@"^(РАСПИСАНИЕ|SCHEDULE)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Title();

    [GeneratedRegex(@"(?<from>\d{2}\.\d{2}\.\d{4})\s*[-–—]\s*(?<to>\d{2}\.\d{2}\.\d{4})")]
    private static partial Regex Week();

    [GeneratedRegex(@"_\d+$")]
    private static partial Regex Subgroup();

    [GeneratedRegex(@"(?<start>\d{1,2}:\d{2})\s*[-–—]\s*(?<end>\d{1,2}:\d{2})")]
    private static partial Regex Time();

    [GeneratedRegex(@"^(?<subject>.*?)\s*\((?<type>[^().]+)\)$")]
    private static partial Regex SubjectWithType();

    [GeneratedRegex(@"(?<day>\d{1,2})\s+(?<month>\p{L}+)\s+(?<year>\d{4})")]
    private static partial Regex RussianDate();

    [GeneratedRegex(@"(?<month>\p{L}+)\s+(?<day>\d{1,2}),\s*(?<year>\d{4})")]
    private static partial Regex EnglishDate();

    [GeneratedRegex(@"\d+")]
    private static partial Regex Digits();
}
