namespace Paraplan.Parsers.Vsu.Parsing;

/// <summary>How a schedule file is laid out, which decides the parser.</summary>
public enum Layout
{
    /// <summary>Not a schedule: a subgroup list, a calendar or something new.</summary>
    Unknown,
    /// <summary>A week of classes, see <see cref="TimetableSheet"/>.</summary>
    Classes,
    /// <summary>Credit tests, exams or defenses, see <see cref="AssessmentSheet"/>.</summary>
    Session,
}

public static class Layouts
{
    /// <summary>
    /// Tells the layout by the file itself, not by the link text: a link may say «Расписание сессии»
    /// over a week of classes. A «Дата» header means a session schedule; a title with a week means classes.
    /// </summary>
    public static Layout Detect(Sheet sheet) =>
        AssessmentSheet.Fits(sheet) ? Layout.Session
        : TimetableSheet.Fits(sheet) ? Layout.Classes
        : Layout.Unknown;
}
