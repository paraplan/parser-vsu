namespace Paraplan.Parsers.Vsu.Parsing;

/// <summary>What kind of class it is, whatever the file calls it: «Лек», «лек», «lecture» are all <see cref="Lecture"/>.</summary>
/// <remarks>Language-neutral, so the app can show it in the student's language, English schedules included.</remarks>
public enum LessonType
{
    /// <summary>«Лек», «lecture».</summary>
    Lecture,
    /// <summary>«ПЗ», practical class or seminar.</summary>
    Practice,
    /// <summary>«Лаб», «laboratory».</summary>
    Lab,
    /// <summary>«Зач», «Зачет», «credit».</summary>
    Credit,
    /// <summary>«Экз», «Экзамен», «exam».</summary>
    Exam,
    /// <summary>«Конс», a consultation before an exam.</summary>
    Consultation,
    /// <summary>«Куср», coursework.</summary>
    Coursework,
    /// <summary>«КонтРаб», a test paper.</summary>
    Test,
    /// <summary>«Вне», an out-of-class activity.</summary>
    Extracurricular,
    /// <summary>«УСР», «GIW»: guided independent work.</summary>
    IndependentWork,
}

public static partial class LessonTypes
{
    /// <summary>Every way the files write a type, lowercase and without a trailing period.</summary>
    private static readonly Dictionary<string, LessonType> Words = new(StringComparer.OrdinalIgnoreCase)
    {
        ["лек"] = LessonType.Lecture, ["лекция"] = LessonType.Lecture, ["lecture"] = LessonType.Lecture,
        ["пз"] = LessonType.Practice, ["практ"] = LessonType.Practice, ["сем"] = LessonType.Practice, ["семинар"] = LessonType.Practice,
        ["practical class"] = LessonType.Practice, ["seminar"] = LessonType.Practice,
        ["лаб"] = LessonType.Lab, ["лабораторная"] = LessonType.Lab, ["laboratory"] = LessonType.Lab,
        ["зач"] = LessonType.Credit, ["зачет"] = LessonType.Credit, ["зачёт"] = LessonType.Credit, ["credit"] = LessonType.Credit,
        ["экз"] = LessonType.Exam, ["экзамен"] = LessonType.Exam, ["exam"] = LessonType.Exam,
        ["конс"] = LessonType.Consultation, ["консультация"] = LessonType.Consultation, ["consultation"] = LessonType.Consultation,
        ["куср"] = LessonType.Coursework, ["coursework"] = LessonType.Coursework,
        ["контраб"] = LessonType.Test, ["test"] = LessonType.Test,
        ["вне"] = LessonType.Extracurricular,
        ["уср"] = LessonType.IndependentWork, ["giw"] = LessonType.IndependentWork,
    };

    /// <summary>«Лек», «лаб.», «practical class» → the type; null for anything else, e.g. «англ. яз.».</summary>
    public static LessonType? Parse(string text) =>
        Words.TryGetValue(text.Squash().TrimEnd('.').TrimEnd(), out var type) ? type : null;

    /// <summary>
    /// Like <see cref="Parse"/>, but also a type followed by a remark: «Лек (off)», «Лек offl» → Lecture and «off», «offl».
    /// </summary>
    public static (LessonType? Type, string? Remark) Find(string text)
    {
        if (Parse(text) is { } type)
            return (type, null);

        return LeadingWord().Match(text.Squash()) is { Success: true } match && Parse(match.Groups["word"].Value) is { } leading
            ? (leading, match.Groups["rest"].Value.Trim('(', ')', ' ') is { Length: > 0 } remark ? remark : null)
            : (null, null);
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"^(?<word>[^\s(]+)\s*(?<rest>.*)$")]
    private static partial System.Text.RegularExpressions.Regex LeadingWord();
}
