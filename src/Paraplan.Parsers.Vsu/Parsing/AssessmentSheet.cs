using System.Globalization;
using System.Text.RegularExpressions;

namespace Paraplan.Parsers.Vsu.Parsing;

/// <summary>Parses a credit, exam or coursework defense schedule. Every VSU faculty exports them from the same system.</summary>
/// <remarks>
/// <code>
///  7  РАСПИСАНИЕ ЭКЗАМЕНОВ                                           ← kind
/// 12  A: Дата   B: 1 курс                 D: 1 курс                  ← course
/// 13            B: Психология (8сем)      D: …                       ← specialty
/// 14            B: 26Пс1д                 D: 26Пс2д                  ← group
/// 15            B: 26Пс1д_1  C: 26Пс1д_2  D: 26Пс2д_1                ← subgroup (missing or repeating the group in some files)
/// 16  A: 04.01.2027 Понедельник   B: Консульт. Деятельность практического психолога
///                                    ст.преп. Каратерзи В. А.
///                                    ауд. 13 (ФСП, ФФКиС), 14:40
/// </code>
/// One row per day; a day may take several rows when its date cell is left empty below.
/// Everything about an assessment is in one cell: subject, teachers, room, start time and sometimes a note.
/// Signatures below the table («Декан …», «Согласовано») end it.
/// </remarks>
public static partial class AssessmentSheet
{
    private const int DateColumn = 1;
    private const int FirstGroupColumn = 2;
    private const string Consultation = "Консульт.";

    public static AssessmentSchedule Parse(Sheet sheet)
    {
        var headerRow = sheet.FindRow(1, row => sheet[row, DateColumn] == "Дата")
            ?? throw Invalid("Header row («Дата») not found.");

        var title = Enumerable.Range(1, headerRow - 1)
            .Select(row => sheet[row, DateColumn])
            .FirstOrDefault(text => text.StartsWith("РАСПИСАНИЕ", StringComparison.OrdinalIgnoreCase))
            ?? throw Invalid("Title («РАСПИСАНИЕ …») not found.");

        var firstRow = sheet.FindRow(headerRow + 1, row => DateOf(sheet[row, DateColumn]) is not null)
            ?? throw Invalid("No dates found.");

        // Course, specialty, group and, if present, subgroup rows.
        int? subgroupRow = (firstRow - headerRow) switch
        {
            4 => headerRow + 3,
            3 => null,
            var rows => throw Invalid($"Expected 3 or 4 header rows, found {rows}."),
        };

        var header = FileHeader.Read(sheet, headerRow);
        var (groups, slots) = GroupHeader.Read(
            sheet, FirstGroupColumn, headerRow, headerRow + 1, headerRow + 2, subgroupRow, header.StudyForm);

        return new AssessmentSchedule(
            header.Faculty, header.StudyForm, KindOf(title), title, groups, ReadAssessments(sheet, firstRow, slots));
    }

    private static List<Assessment> ReadAssessments(Sheet sheet, int firstRow, SortedDictionary<int, Slot> slots)
    {
        var assessments = new List<Assessment>();
        DateOnly? date = null;

        for (var row = firstRow; row <= sheet.RowCount; row++)
        {
            var dateText = sheet[row, DateColumn];
            if (DateOf(dateText) is { } day)
                date = day;
            else if (dateText.Length > 0)
                break; // Signatures below the table.

            foreach (var column in slots.Keys)
            {
                var text = sheet[row, column];
                if (text.Length == 0 || !sheet.IsAnchor(row, column))
                    continue;

                var entry = ParseEntry(text);
                foreach (var (group, subgroups) in GroupHeader.Attendees(slots, sheet.AreaOf(row, column)))
                {
                    assessments.Add(new Assessment(
                        group, subgroups, date!.Value, entry.Start, entry.Subject,
                        entry.IsConsultation, entry.Teachers, entry.Room, entry.Note));
                }
            }
        }

        return assessments;
    }

    /// <summary>
    /// «Консульт. Общая психология доц. Бахмат Е. М. ауд. 38 (ФСП, ФФКиС), 14:40»:
    /// the last time in the cell, a note after it, room from the last «ауд.» before it,
    /// teachers by their initials and the subject before them.
    /// Works the same whether the parts are on separate lines or on one.
    /// </summary>
    private static Entry ParseEntry(string text)
    {
        var rest = text;

        TimeOnly? start = null;
        string? note = null;
        if (Time().Matches(rest) is { Count: > 0 } times)
        {
            var time = times[^1];
            start = new TimeOnly(int.Parse(time.Groups["hour"].Value), int.Parse(time.Groups["minute"].Value));
            note = Text.Clean(rest[(time.Index + time.Length)..]).TrimStart(',', ' ');
            note = note.Length > 0 ? note : null;
            rest = rest[..time.Index];
        }

        string? room = null;
        var roomAt = rest.LastIndexOf("ауд.", StringComparison.OrdinalIgnoreCase);
        if (roomAt >= 0)
        {
            room = Text.Clean(rest[roomAt..]).TrimEnd(',', ' ');
            room = room.Length > 0 ? room : null;
            rest = rest[..roomAt];
        }

        var teachers = Teacher().Matches(rest);
        if (teachers.Count > 0)
            rest = rest[..teachers[0].Index];

        var subject = rest.Squash();
        var isConsultation = subject.StartsWith(Consultation, StringComparison.Ordinal);
        if (isConsultation)
            subject = subject[Consultation.Length..].Squash();

        return new Entry(
            Text.Clean(subject).TrimEnd(',', ' '),
            isConsultation,
            teachers.Select(m => Text.People(m.Groups["name"].Value)).ToList(),
            room,
            start,
            note);
    }

    /// <summary>«04.01.2027 Понедельник» or «9.12.2026 Среда» → a date; null when the text is not a date.</summary>
    /// <exception cref="InvalidDataException">The text looks like a date that does not exist: «31.02.2027».</exception>
    private static DateOnly? DateOf(string text)
    {
        if (Date().Match(text) is not { Success: true } match)
            return null;

        return DateOnly.TryParseExact(match.Value, "d.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw Invalid($"No such date: «{match.Value}».");
    }

    private static AssessmentKind KindOf(string title) =>
        title.Contains("ЗАЩИТ", StringComparison.OrdinalIgnoreCase) ? AssessmentKind.Defense
        : title.Contains("ЭКЗАМЕН", StringComparison.OrdinalIgnoreCase) ? AssessmentKind.Exam
        : title.Contains("ЗАЧ", StringComparison.OrdinalIgnoreCase) ? AssessmentKind.Credit
        : throw Invalid($"Unknown kind in «{title}».");

    private static InvalidDataException Invalid(string message) => new($"Unexpected assessment layout: {message}");

    private sealed record Entry(
        string Subject, bool IsConsultation, IReadOnlyList<string> Teachers, string? Room, TimeOnly? Start, string? Note);

    [GeneratedRegex(@"^\d{1,2}\.\d{2}\.\d{4}")]
    private static partial Regex Date();

    // «14:40» or «11.30», not part of a longer number and only a real time: «до 31.12» is not one.
    [GeneratedRegex(@"(?<!\d)(?<hour>[01]?\d|2[0-3])[:.](?<minute>[0-5]\d)(?!\d)")]
    private static partial Regex Time();

    // An optional academic title, then «Фамилия И. О.»; the second initial is sometimes lowercase («М.ф.»).
    [GeneratedRegex(@"(?:(?:ст\.\s*)?преп\.|доц\.|проф\.|асс\.|ассист\.)?\s*(?<name>[А-ЯЁ][а-яё]+(?:-[А-ЯЁ][а-яё]+)?\s+[А-ЯЁ]\.\s*[А-ЯЁа-яё]\.)")]
    private static partial Regex Teacher();
}
