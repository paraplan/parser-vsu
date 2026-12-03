namespace Paraplan.Parsers.Vsu.Parsing;

/// <summary>A credit or exam schedule («расписание зачётов / экзаменов») for several groups.</summary>
/// <param name="Title">As written in the file, e.g. «РАСПИСАНИЕ ДИФФЕРЕНЦИРОВАННОГО ЗАЧЕТА ПО ПРАКТИКЕ».</param>
public sealed record AssessmentSchedule(
    AssessmentKind Kind,
    string Title,
    IReadOnlyList<Group> Groups,
    IReadOnlyList<Assessment> Assessments);

public enum AssessmentKind
{
    /// <summary>«Зачёт», including graded ones («дифференцированный зачёт»).</summary>
    Credit,
    Exam,
}

/// <summary>One credit test, exam or pre-exam consultation for one group, as written in the file.</summary>
/// <param name="Subgroups">
/// Subgroups that attend; all of them when it is for the whole group.
/// Empty when the file does not split groups into subgroups.
/// </param>
/// <param name="IsConsultation">A consultation before the exam («Консульт.»), not the exam itself.</param>
/// <param name="Teachers">Names without academic titles: «доц. Бахмат Е. М.» → «Бахмат Е. М.».</param>
public sealed record Assessment(
    string Group,
    IReadOnlyList<string> Subgroups,
    DateOnly Date,
    TimeOnly? Start,
    string Subject,
    bool IsConsultation,
    IReadOnlyList<string> Teachers,
    string? Room);
