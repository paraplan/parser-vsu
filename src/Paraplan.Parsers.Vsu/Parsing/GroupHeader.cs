using System.Text.RegularExpressions;

namespace Paraplan.Parsers.Vsu.Parsing;

/// <summary>
/// The group header shared by class and assessment schedules: one column per subgroup
/// (or per group, when a file has no subgroup row), with course, specialty and group above it.
/// </summary>
internal static partial class GroupHeader
{
    /// <param name="fileForm">The form of study from the file header, for groups whose names do not tell.</param>
    public static (List<Group> Groups, SortedDictionary<int, Slot> Slots) Read(
        Sheet sheet, int firstColumn, int courseRow, int specialtyRow, int groupRow, int? subgroupRow, StudyForm fileForm)
    {
        var slots = new SortedDictionary<int, Slot>();
        var headers = new List<(string Name, int Course, string Specialty)>();
        var subgroups = new Dictionary<string, List<string>>();

        for (var column = firstColumn; column <= sheet.ColumnCount; column++)
        {
            var name = sheet[groupRow, column];
            var subgroup = subgroupRow is { } row ? sheet[row, column] : null;
            if (name.Length == 0 || subgroup is "")
                continue;

            // Some files repeat the group name in the subgroup row: the group is not split.
            if (subgroup == name)
                subgroup = null;

            slots[column] = new Slot(name, subgroup);

            if (!subgroups.TryGetValue(name, out var list))
            {
                subgroups[name] = list = [];
                headers.Add((name, CourseOf(sheet[courseRow, column]), SpecialtyOf(sheet[specialtyRow, column])));
            }

            // A subgroup may head two columns: «23МО1з_1» for two intakes of the same group. It is still one subgroup.
            if (subgroup is not null && !list.Contains(subgroup))
                list.Add(subgroup);
        }

        var groups = headers
            .Select(h => new Group(
                h.Name,
                StudyForms.FromGroupName(h.Name) is var form and not StudyForm.Unknown ? form : fileForm,
                h.Course,
                h.Specialty,
                subgroups[h.Name]))
            .ToList();
        return (groups, slots);
    }

    /// <summary>Who attends a cell spanning <paramref name="area"/>: grouped by group, in column order.</summary>
    public static IEnumerable<(string Group, IReadOnlyList<string> Subgroups)> Attendees(
        SortedDictionary<int, Slot> slots, Area area) =>
        slots
            .Where(s => s.Key >= area.Left && s.Key <= area.Right)
            .GroupBy(s => s.Value.Group, s => s.Value.Subgroup)
            .Select(g => (g.Key, (IReadOnlyList<string>)g.OfType<string>().Distinct().ToList()));

    /// <summary>«1 курс» or «1 year» → 1.</summary>
    private static int CourseOf(string text) =>
        Digits().Match(text) is { Success: true } match ? int.Parse(match.Value) : 0;

    /// <summary>
    /// Drops the program length that some files append and a trailing period:
    /// «Психология (8сем)» → «Психология», «Правоведение.» → «Правоведение».
    /// </summary>
    private static string SpecialtyOf(string text) => Text.Label(Semesters().Replace(text, ""));

    [GeneratedRegex(@"\d+")]
    private static partial Regex Digits();

    [GeneratedRegex(@"\s*\(\d+\s*сем\)$")]
    private static partial Regex Semesters();
}

/// <param name="Subgroup">Null when the file has no subgroup row.</param>
internal sealed record Slot(string Group, string? Subgroup);
