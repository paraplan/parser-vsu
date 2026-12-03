namespace Paraplan.Parsers.Vsu.Parsing;

/// <summary>A credit, exam or coursework defense schedule («расписание зачётов / экзаменов / защит») for several groups.</summary>
/// <param name="Title">As written in the file, e.g. «РАСПИСАНИЕ ДИФФЕРЕНЦИРОВАННОГО ЗАЧЕТА ПО ПРАКТИКЕ».</param>
/// <param name="Faculty">As the file names it, e.g. «Социальной педагогики и психологии».</param>
/// <param name="StudyForm">As the file header declares it; each group also has its own, which is more reliable.</param>
public sealed record AssessmentSchedule(
    string? Faculty,
    StudyForm StudyForm,
    AssessmentKind Kind,
    string Title,
    IReadOnlyList<Group> Groups,
    IReadOnlyList<Assessment> Assessments);

public enum AssessmentKind
{
    /// <summary>«Зачёт», including graded ones («дифференцированный зачёт»).</summary>
    Credit,
    Exam,
    /// <summary>Coursework defense («защита курсовых работ»).</summary>
    Defense,
}

/// <summary>One credit test, exam, consultation or defense for one group, as written in the file.</summary>
/// <param name="Subgroups">
/// Subgroups that attend; all of them when it is for the whole group.
/// Empty when the file does not split groups into subgroups.
/// </param>
/// <param name="IsConsultation">A consultation before the exam («Консульт.»), not the exam itself.</param>
/// <param name="Teachers">Names without academic titles: «доц. Бахмат Е. М.» → «Бахмат Е. М.».</param>
/// <param name="Note">Text after the time, e.g. «в соответствии с графиком защиты кафедры …».</param>
public sealed record Assessment(
    string Group,
    IReadOnlyList<string> Subgroups,
    DateOnly Date,
    TimeOnly? Start,
    string Subject,
    bool IsConsultation,
    IReadOnlyList<string> Teachers,
    string? Room,
    string? Note);
