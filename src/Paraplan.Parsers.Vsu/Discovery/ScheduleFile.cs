namespace Paraplan.Parsers.Vsu.Discovery;

/// <summary>A link to a schedule spreadsheet found on a faculty page.</summary>
/// <param name="Title">Link text.</param>
/// <param name="StudyForm">Taken from the table column the link is in.</param>
/// <param name="Kind">Taken from the link text.</param>
public sealed record ScheduleFile(
    Faculty Faculty,
    string Title,
    Uri Url,
    StudyForm StudyForm,
    ScheduleKind Kind);

public enum StudyForm
{
    Unknown,
    /// <summary>ДФПО, «дневная форма получения образования».</summary>
    FullTime,
    /// <summary>ЗФПО, «заочная форма получения образования».</summary>
    PartTime,
}

public enum ScheduleKind
{
    Unknown,
    /// <summary>Classes, including schedule changes.</summary>
    Classes,
    /// <summary>Credit tests («зачёты»), including graded and internship ones.</summary>
    Credits,
    Exams,
    /// <summary>Coursework defenses.</summary>
    Defenses,
    /// <summary>Academic calendar («график образовательного процесса»).</summary>
    Calendar,
}
