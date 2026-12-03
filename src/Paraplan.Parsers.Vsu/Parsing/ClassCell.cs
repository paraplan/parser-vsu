using System.Text;
using System.Text.RegularExpressions;

namespace Paraplan.Parsers.Vsu.Parsing;

/// <summary>
/// The three cells of one class in a timetable: subject with its type, teacher, room.
/// They may describe several parts of a group at once, with «/» between the parts.
/// </summary>
/// <remarks>
/// <code>
/// Педагогика (Лек)                          ← one class for everyone
/// Иностранный язык (ПЗ, нем)                ← one class for a part of the group: the German speakers
/// Иностранный язык (ПЗ, англ1 / фр)         ← two parts, the same subject: the alternatives are in the parentheses
/// Иностранный язык (ПЗ, фр) / Основы ИТ (лаб., подгр1)   ← two parts, different subjects
/// Дорофеенко М. Л. / Молодечкин Н.А.        ← a teacher per part, or one for all
/// ауд. 319/308                              ← a room per part, «ауд.» written once; or one for all
/// </code>
/// A «/» counts only outside parentheses: «(Chekhov street 11/44)» is an address, not two rooms.
/// Parts are split only when the cells agree on it, so a stray «/» in a subject does not split a class.
/// </remarks>
internal static partial class ClassCell
{
    /// <param name="Audience">
    /// The part of the group the class is for, as the cell says: «нем», «англ, подгр. 2», «подгр. 6»; null for everyone.
    /// </param>
    public sealed record Part(string Subject, LessonType? Type, string? Audience, string? Teacher, string? Room);

    public static IReadOnlyList<Part> Read(string subject, string teacher, string room)
    {
        var teachers = SplitTopLevel(teacher);
        var rooms = SplitTopLevel(room);
        var subjects = SplitSubject(subject, teachers.Count, rooms.Count);

        return subjects
            .Select((text, i) =>
            {
                var (name, type, audience) = SplitType(text);
                return new Part(
                    name,
                    type,
                    audience,
                    NullIfEmpty(Text.People(Pick(teachers, i, subjects.Count, teacher, joinWith: ", "))),
                    NullIfEmpty(Text.Room(PickRoom(rooms, i, subjects.Count, room))));
            })
            .ToList();
    }

    /// <summary>The subject text of every part, each with its own parentheses.</summary>
    private static List<string> SplitSubject(string text, int teachers, int rooms)
    {
        bool Agree(int parts) => teachers == parts || rooms == parts;

        // «A (ПЗ, фр) / B (лаб., подгр1)»: whole classes side by side.
        var parts = SplitTopLevel(text);
        if (parts.Count > 1 && (parts.All(p => p.EndsWith(')')) || Agree(parts.Count)))
            return parts;

        // «Иностранный язык (ПЗ, англ1 / фр)»: one subject, alternatives for who attends. The type is written once.
        if (LastParentheses().Match(text) is { Success: true } match && match.Groups["inner"].Value.Contains('/'))
        {
            var alternatives = match.Groups["inner"].Value.Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (alternatives.Length > 1 && Agree(alternatives.Length))
            {
                var subject = text[..match.Index].TrimEnd();
                var type = alternatives[0].Split(',')[0].Trim();
                return alternatives
                    .Select(alternative =>
                        alternative == alternatives[0] || alternative.Split(',')[0].Trim().Equals(type, StringComparison.OrdinalIgnoreCase)
                            ? $"{subject} ({alternative})"
                            : $"{subject} ({type}, {alternative})")
                    .ToList();
            }
        }

        return [text];
    }

    /// <summary>
    /// Finds the parentheses with the type, wherever they are, by the type itself rather than by position:
    /// <code>
    /// Педагогика (Лек)                          → «Педагогика», Lecture
    /// Основы ИТ (лаб., подгр1)                  → «Основы ИТ», Lab, «подгр. 1»
    /// Иностранный язык (ПЗ) (англ. яз.)         → «Иностранный язык (англ. яз.)», Practice
    /// Иностранный язык (английский) (ПЗ)        → «Иностранный язык (английский)», Practice
    /// Физ.культура(спец.группа)                 → «Физ.культура(спец.группа)», no type
    /// </code>
    /// Other parentheses stay in the subject: they tell what is studied («англ. яз.»), not who attends.
    /// Who attends is what follows the type after a comma.
    /// </summary>
    private static (string Subject, LessonType? Type, string? Audience) SplitType(string text)
    {
        foreach (var parentheses in Parentheses().Matches(text).Reverse())
        {
            var tokens = parentheses.Groups["inner"].Value.Split(',', StringSplitOptions.TrimEntries);
            if (LessonTypes.Find(tokens[0]) is not ({ } type, var remark))
                continue;

            // A remark on the type, «Лек (off)», is kept with the subject rather than lost: «… (off)».
            var subject = text.Remove(parentheses.Index, parentheses.Length) + (remark is null ? "" : $" ({remark})");
            return (Text.Clean(subject), type, NullIfEmpty(Audience(string.Join(", ", tokens.Skip(1)))));
        }

        return (Text.Clean(text), null, null);
    }

    /// <summary>«англ, подгр3» → «англ, подгр. 3»; «6 подгр» → «подгр. 6»: the same subgroup always reads the same way.</summary>
    private static string Audience(string text) =>
        string.Join(", ", text
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(token => Subgroup().Match(token) is { Success: true } number
                ? $"подгр. {number.Groups["before"].Value}{number.Groups["after"].Value}"
                : Text.Clean(token)));

    /// <summary>A part's own value when every part has one, the single value when it is shared, the whole text otherwise.</summary>
    private static string Pick(List<string> values, int index, int parts, string whole, string joinWith) =>
        values.Count == parts ? values[index]
        : values.Count == 1 ? values[0]
        : string.Join(joinWith, values.Count > 0 ? values : [whole]);

    /// <summary>Like <see cref="Pick"/>, but «ауд. 319/308» gives the second room its «ауд.» back.</summary>
    private static string PickRoom(List<string> rooms, int index, int parts, string whole)
    {
        if (parts == 1 || rooms.Count != parts)
            return rooms.Count == 1 ? rooms[0] : whole;

        var room = rooms[index];
        return room.Length > 0 && char.IsDigit(room[0]) && RoomPrefix().Match(rooms[0]) is { Success: true } prefix
            ? prefix.Value + room
            : room;
    }

    /// <summary>Splits on «/» outside parentheses.</summary>
    private static List<string> SplitTopLevel(string text)
    {
        var parts = new List<string>();
        var current = new StringBuilder();
        var depth = 0;

        foreach (var c in text)
        {
            if (c == '(') depth++;
            else if (c == ')') depth = Math.Max(0, depth - 1);

            if (c == '/' && depth == 0)
            {
                parts.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }

        parts.Add(current.ToString());
        return parts.Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
    }

    private static string? NullIfEmpty(string text) => text.Length == 0 ? null : text;

    // Parentheses, with one level of nesting inside: «(Лек)», «(лаб., подгр1)», «(англ. яз.)», «(Лек (off))».
    [GeneratedRegex(@"\((?<inner>(?:[^()]|\([^()]*\))*)\)")]
    private static partial Regex Parentheses();

    [GeneratedRegex(@"\((?<inner>[^()]*)\)\s*$")]
    private static partial Regex LastParentheses();

    // «подгр3», «подгр 2», «подгр. 2», «6 подгр»
    [GeneratedRegex(@"^(?:подгр\.?\s*(?<before>\d+)|(?<after>\d+)\s*подгр\.?)$", RegexOptions.IgnoreCase)]
    private static partial Regex Subgroup();

    // «ауд. » in «ауд. 319»: everything before the number.
    [GeneratedRegex(@"^\D+")]
    private static partial Regex RoomPrefix();
}
