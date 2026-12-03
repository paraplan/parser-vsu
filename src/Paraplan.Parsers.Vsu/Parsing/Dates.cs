using System.Globalization;
using System.Text.RegularExpressions;

namespace Paraplan.Parsers.Vsu.Parsing;

/// <summary>
/// Reads a date from a cell, however it was written: as text in any of the ways VSU files write dates,
/// or as a real Excel date, which a person may type in by hand.
/// </summary>
/// <remarks>
/// <code>
/// 04.01.2027 Понедельник     ← session schedules
/// 30 ноября 2026 г.          ← class schedules
/// November 30, 2026          ← English class schedules
/// </code>
/// </remarks>
internal static partial class Dates
{
    /// <summary>The date in a cell; null when the cell holds no date.</summary>
    /// <exception cref="InvalidDataException">The cell holds a date that does not exist: «31.02.2027».</exception>
    public static DateOnly? Read(Sheet sheet, int row, int column) =>
        sheet.DateAt(row, column) ?? Parse(sheet[row, column]);

    /// <summary>The date at the start of <paramref name="text"/> or written in words in it; null when there is none.</summary>
    /// <exception cref="InvalidDataException">The text holds a date that does not exist: «31 ноября 2026 г.».</exception>
    public static DateOnly? Parse(string text)
    {
        if (Numeric().Match(text) is { Success: true } numeric)
            return Create(text, numeric.Groups["year"].Value, int.Parse(numeric.Groups["month"].Value, CultureInfo.InvariantCulture), numeric.Groups["day"].Value);

        Match[] inWords = [Russian().Match(text), English().Match(text)];
        foreach (var words in inWords)
        {
            if (words.Success && Months.TryGetValue(words.Groups["month"].Value, out var month))
                return Create(text, words.Groups["year"].Value, month, words.Groups["day"].Value);
        }

        return null;
    }

    private static DateOnly Create(string text, string year, int month, string day)
    {
        var y = int.Parse(year, CultureInfo.InvariantCulture);
        var d = int.Parse(day, CultureInfo.InvariantCulture);
        return y >= 1 && month is >= 1 and <= 12 && d >= 1 && d <= DateTime.DaysInMonth(y, month)
            ? new DateOnly(y, month, d)
            : throw new InvalidDataException($"No such date: «{text}».");
    }

    private static readonly Dictionary<string, int> Months = new(StringComparer.OrdinalIgnoreCase)
    {
        ["января"] = 1, ["февраля"] = 2, ["марта"] = 3, ["апреля"] = 4, ["мая"] = 5, ["июня"] = 6,
        ["июля"] = 7, ["августа"] = 8, ["сентября"] = 9, ["октября"] = 10, ["ноября"] = 11, ["декабря"] = 12,
        ["January"] = 1, ["February"] = 2, ["March"] = 3, ["April"] = 4, ["May"] = 5, ["June"] = 6,
        ["July"] = 7, ["August"] = 8, ["September"] = 9, ["October"] = 10, ["November"] = 11, ["December"] = 12,
    };

    // At the start only: a number like «12.2026» deep inside other text is not a date.
    [GeneratedRegex(@"^(?<day>\d{1,2})\.(?<month>\d{2})\.(?<year>\d{4})(?!\d)")]
    private static partial Regex Numeric();

    [GeneratedRegex(@"(?<day>\d{1,2})\s+(?<month>\p{L}+)\s+(?<year>\d{4})")]
    private static partial Regex Russian();

    [GeneratedRegex(@"(?<month>\p{L}+)\s+(?<day>\d{1,2}),\s*(?<year>\d{4})")]
    private static partial Regex English();
}
