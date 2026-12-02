using System.Text.RegularExpressions;

namespace Paraplan.Parsers.Vsu.Discovery;

/// <summary>Detects the schedule kind from the link text. Rules are checked in order; the first match wins.</summary>
public static partial class KindClassifier
{
    private static readonly (Regex Pattern, ScheduleKind Kind)[] Rules =
    [
        (Defenses(), ScheduleKind.Defenses),
        (Calendar(), ScheduleKind.Calendar),
        (Exams(), ScheduleKind.Exams),
        (Credits(), ScheduleKind.Credits),
        (Classes(), ScheduleKind.Classes),
    ];

    public static ScheduleKind Classify(string title)
    {
        foreach (var (pattern, kind) in Rules)
        {
            if (pattern.IsMatch(title))
                return kind;
        }

        return ScheduleKind.Unknown;
    }

    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    [GeneratedRegex(@"защит", Options)]
    private static partial Regex Defenses();

    [GeneratedRegex(@"график\s+образовательного\s+процесса", Options)]
    private static partial Regex Calendar();

    [GeneratedRegex(@"экзамен", Options)]
    private static partial Regex Exams();

    // Matches «зачёт», «зачета», «зачетов», «Диф. зач.»
    [GeneratedRegex(@"зач(?:[её]т|\.)", Options)]
    private static partial Regex Credits();

    [GeneratedRegex(@"расписани|schedule", Options)]
    private static partial Regex Classes();
}
