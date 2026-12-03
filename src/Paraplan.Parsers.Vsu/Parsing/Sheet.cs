using System.Globalization;
using System.Text;
using ExcelDataReader;

namespace Paraplan.Parsers.Vsu.Parsing;

/// <summary>
/// The first worksheet of an Excel file (.xlsx or .xls) as a grid of text, with merged areas resolved.
/// Rows and columns are 1-based, as in Excel: cell D16 is <c>sheet[16, 4]</c>.
/// </summary>
public sealed class Sheet
{
    // .xls files use legacy code pages that .NET does not register by default.
    static Sheet() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    private readonly string[][] _cells;
    private readonly Dictionary<(int Row, int Column), Area> _merged = new();

    private Sheet(string[][] cells, IEnumerable<Area> merged)
    {
        _cells = cells;
        ColumnCount = cells.Length == 0 ? 0 : cells.Max(row => row.Length);

        foreach (var area in merged)
            for (var row = area.Top; row <= area.Bottom; row++)
                for (var column = area.Left; column <= area.Right; column++)
                    _merged[(row, column)] = area;
    }

    public int RowCount => _cells.Length;
    public int ColumnCount { get; }

    public static Sheet Load(string path)
    {
        using var stream = File.OpenRead(path);
        return Load(stream);
    }

    public static Sheet Load(Stream stream)
    {
        using var reader = ExcelReaderFactory.CreateReader(stream);

        var rows = new List<string[]>();
        while (reader.Read())
        {
            var row = new string[reader.FieldCount];
            for (var i = 0; i < row.Length; i++)
                row[i] = Format(reader.GetValue(i));
            rows.Add(row);
        }

        // ExcelDataReader counts from 0.
        var merged = (reader.MergeCells ?? [])
            .Select(m => new Area(m.FromRow + 1, m.FromColumn + 1, m.ToRow + 1, m.ToColumn + 1))
            .ToList();

        return new Sheet(rows.ToArray(), merged);
    }

    /// <summary>A sheet built from text, for checking parsers on layouts no real file has yet.</summary>
    /// <param name="rows">Row by row, from row 1 and column A.</param>
    /// <param name="merged">Merged areas, 1-based.</param>
    public static Sheet FromRows(IEnumerable<string[]> rows, IEnumerable<Area>? merged = null) =>
        new(rows.ToArray(), merged ?? []);

    /// <summary>Cell text as Excel shows it: every cell of a merged area shows the area's value.</summary>
    public string this[int row, int column]
    {
        get
        {
            var (top, left, _, _) = AreaOf(row, column);
            return top >= 1 && top <= _cells.Length && left >= 1 && left <= _cells[top - 1].Length
                ? _cells[top - 1][left - 1]
                : "";
        }
    }

    /// <summary>The first row from <paramref name="from"/> on that matches, or null.</summary>
    public int? FindRow(int from, Func<int, bool> match)
    {
        for (var row = from; row <= RowCount; row++)
        {
            if (match(row))
                return row;
        }

        return null;
    }

    /// <summary>The merged area containing the cell, or the cell itself.</summary>
    public Area AreaOf(int row, int column) =>
        _merged.TryGetValue((row, column), out var area) ? area : new Area(row, column, row, column);

    /// <summary>False for cells hidden under the top-left cell of a merged area.</summary>
    public bool IsAnchor(int row, int column)
    {
        var area = AreaOf(row, column);
        return area.Top == row && area.Left == column;
    }

    private static string Format(object? value) => value switch
    {
        null => "",
        string text => text.Squash(),
        double number => number.ToString(CultureInfo.InvariantCulture),
        DateTime date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)?.Squash() ?? "",
    };
}

/// <summary>A rectangle of cells, 1-based and inclusive.</summary>
public readonly record struct Area(int Top, int Left, int Bottom, int Right);
