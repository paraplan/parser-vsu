namespace Paraplan.Parsers.Vsu.Parsing;

/// <summary>A week of classes for several groups, as published in one file.</summary>
public sealed record Timetable(
    DateOnly From,
    DateOnly To,
    IReadOnlyList<Group> Groups,
    IReadOnlyList<Lesson> Lessons);

/// <param name="Name">For example, «26ДО1д».</param>
/// <param name="Subgroups">For example, «26ДО1д_1», «26ДО1д_2».</param>
public sealed record Group(string Name, int Course, string Specialty, IReadOnlyList<string> Subgroups);

/// <summary>One class for one group, exactly as written in the file.</summary>
/// <param name="Subgroups">Subgroups that attend; all of them when the class is for the whole group.</param>
/// <param name="Number">Class number within the day («пара»).</param>
/// <param name="Type">
/// Abbreviation from the parentheses after the subject: «Лек», «ПЗ», «Лаб», «Зач», «Экз», «lecture», …
/// Null when there is none, e.g. «Кураторский час».
/// </param>
/// <param name="Room">For example, «ауд. 210 (ПФ)» or «Academic building No. 2, room 111 (Chekhov street 11/44)».</param>
public sealed record Lesson(
    string Group,
    IReadOnlyList<string> Subgroups,
    DateOnly Date,
    int Number,
    TimeOnly Start,
    TimeOnly End,
    string Subject,
    string? Type,
    string? Teacher,
    string? Room);
