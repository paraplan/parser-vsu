namespace Paraplan.Parsers.Vsu.Parsing;

/// <summary>A week of classes for several groups, as published in one file.</summary>
/// <param name="Faculty">As the file names it, e.g. «Педагогический».</param>
/// <param name="StudyForm">As the file header declares it; each group also has its own, which is more reliable.</param>
public sealed record Timetable(
    string? Faculty,
    StudyForm StudyForm,
    DateOnly From,
    DateOnly To,
    IReadOnlyList<Group> Groups,
    IReadOnlyList<Lesson> Lessons);

/// <param name="Name">For example, «26ДО1д».</param>
/// <param name="StudyForm">From the group name («…д» / «…з»), or from the file header when the name does not tell.</param>
/// <param name="Subgroups">From the header, for example «26ДО1д_1», «26ДО1д_2». A student belongs to one of them.</param>
/// <param name="Audiences">
/// Parts of the group that only the classes name, see <see cref="Lesson.Audience"/>: «англ1», «нем», «подгр. 3».
/// They cut across each other: a student may be in «англ1» and «подгр. 3» at once. Null when there are none.
/// </param>
public sealed record Group(
    string Name, StudyForm StudyForm, int Course, string Specialty, IReadOnlyList<string> Subgroups,
    IReadOnlyList<string>? Audiences = null);

/// <summary>One class for one group, exactly as written in the file.</summary>
/// <param name="Subgroups">Subgroups that attend; all of them when the class is for the whole group.</param>
/// <param name="Number">Class number within the day («пара»).</param>
/// <param name="Type">
/// From the parentheses after the subject, in any spelling: «(Лек)», «(лек)», «(lecture)» are all <see cref="LessonType.Lecture"/>.
/// Null when there is none, e.g. «Кураторский час».
/// </param>
/// <param name="Room">For example, «ауд. 210 (ПФ)» or «Academic building No. 2, room 111 (Chekhov street 11/44)».</param>
/// <param name="Audience">
/// The part of <paramref name="Subgroups"/> the class is for, when the cell names one: «Иностранный язык (ПЗ, нем)» is
/// for the German speakers only, and «Основы ИТ (лаб, 6 подгр)» for lab subgroup 6. Null when it is for all of them.
/// </param>
public sealed record Lesson(
    string Group,
    IReadOnlyList<string> Subgroups,
    DateOnly Date,
    int Number,
    TimeOnly Start,
    TimeOnly End,
    string Subject,
    LessonType? Type,
    string? Teacher,
    string? Room,
    string? Audience = null);
