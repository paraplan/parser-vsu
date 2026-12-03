using System.Text.RegularExpressions;

namespace Paraplan.Parsers.Vsu.Parsing;

public enum StudyForm
{
    Unknown,
    /// <summary>ДФПО, «дневная форма получения образования»; groups end with «д» (26ДО1д).</summary>
    FullTime,
    /// <summary>
    /// ЗФПО, «заочная форма получения образования»; groups end with «з» or «зс» (23ПИнж1з, 26Пр1зс).
    /// Includes the distance form («дистанционная»), which the Code on Education treats as a kind of part-time study.
    /// </summary>
    PartTime,
}

public static partial class StudyForms
{
    /// <summary>
    /// From a group name: «26ДО1д», «25БХ2тд», «26ДЗ1д_АНГЛ» → full-time; «23ПИнж1з», «26Пр1зс» → part-time.
    /// The name is the most reliable source: file headers and site columns are sometimes wrong.
    /// </summary>
    public static StudyForm FromGroupName(string name) =>
        GroupSuffix().Match(name) is { Success: true } match
            ? match.Groups["suffix"].Value switch
            {
                var suffix when suffix.Contains('з') => StudyForm.PartTime,
                var suffix when suffix.EndsWith('д') => StudyForm.FullTime,
                _ => StudyForm.Unknown,
            }
            : StudyForm.Unknown;

    /// <summary>From a file header: «Дневная форма получения образования», «Full-time education», «Заочная …», «Дистанционная …».</summary>
    public static StudyForm FromHeader(string text) =>
        Mentions(text, "дневн", "full-time") ? StudyForm.FullTime
        : Mentions(text, "заочн", "part-time", "дистанц", "distance") ? StudyForm.PartTime
        : StudyForm.Unknown;

    private static bool Mentions(string text, params string[] words) =>
        words.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));

    // Year, specialty letters, group number, then the form suffix: 23 ПИнж 1 з; an optional tail after «_».
    [GeneratedRegex(@"^\d{2}\D+?\d+(?<suffix>[а-яё]+)(?:_|$)")]
    private static partial Regex GroupSuffix();
}
