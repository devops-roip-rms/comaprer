using DiffPlex;

namespace Comparer.Core;

public enum Difference { Equal, Removed, Added, Changed }

public sealed record DiffRow(Line? Left, Line? Right)
{
    public Difference Kind =>
        Left is null ? Difference.Added :
        Right is null ? Difference.Removed :
        Left.Text == Right.Text ? Difference.Equal : Difference.Changed;
}

public sealed record Comparison(IReadOnlyList<DiffRow> Rows, int Removed, int Added, int Changed)
{
    public static Comparison Create(Document left, Document right, bool sortLeft, bool sortRight, bool hasHeaders,
        bool columnAOnly = false)
    {
        bool keepLeftHeader = hasHeaders && left.IsCsv && left.Lines.Count > 0;
        bool keepRightHeader = hasHeaders && right.IsCsv && right.Lines.Count > 0;
        bool projectLeft = columnAOnly && left.IsCsv;
        bool projectRight = columnAOnly && right.IsCsv;
        var rows = new List<DiffRow>(Math.Max(left.Lines.Count, right.Lines.Count));
        if (keepLeftHeader || keepRightHeader)
            rows.Add(new DiffRow(keepLeftHeader ? Project(left.Lines[0], projectLeft) : null,
                keepRightHeader ? Project(right.Lines[0], projectRight) : null));

        Line[] leftLines = Arrange(left, keepLeftHeader, sortLeft, projectLeft);
        Line[] rightLines = Arrange(right, keepRightHeader, sortRight, projectRight);
        var differ = new Differ();
        Align(differ, leftLines, rightLines, line => line.Text, rows, (oldLines, newLines) =>
        {
            if (projectLeft && projectRight)
                AppendUnpaired(oldLines, newLines, rows);
            else if (left.IsCsv && right.IsCsv)
                Align(differ, oldLines, newLines, line => line.Key, rows,
                    (oldKeys, newKeys) => AppendUnpaired(oldKeys, newKeys, rows));
            else
                PairByPosition(oldLines, newLines, rows);
        });

        return new Comparison(rows,
            rows.Count(row => row.Kind == Difference.Removed),
            rows.Count(row => row.Kind == Difference.Added),
            rows.Count(row => row.Kind == Difference.Changed));
    }

    private static Line[] Arrange(Document document, bool keepHeader, bool sort, bool project)
    {
        IEnumerable<Line> lines = document.Lines.Skip(keepHeader ? 1 : 0);
        if (sort)
            lines = lines.OrderBy(line => line.Key.Trim(), StringComparer.OrdinalIgnoreCase);
        if (project)
            lines = lines.Select(line => Project(line, project));
        return lines.ToArray();
    }

    private static Line Project(Line line, bool project) =>
        project ? line with { Text = line.Key } : line;

    private static void Align(Differ differ, Line[] left, Line[] right, Func<Line, string> key,
        List<DiffRow> rows, Action<Line[], Line[]> onDifference)
    {
        if (left.Length == 0 || right.Length == 0)
        {
            onDifference(left, right);
            return;
        }

        // DiffPlex splits on newlines. IDs preserve the identity of multiline CSV records.
        var ids = new Dictionary<string, int>(StringComparer.Ordinal);
        string GetId(Line line)
        {
            string value = key(line);
            if (!ids.TryGetValue(value, out int id))
            {
                id = ids.Count + 1;
                ids.Add(value, id);
            }
            return id.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        var diff = differ.CreateLineDiffs(string.Join('\n', left.Select(GetId)),
            string.Join('\n', right.Select(GetId)), ignoreWhitespace: false);
        int oldIndex = 0;
        int newIndex = 0;
        foreach (var block in diff.DiffBlocks)
        {
            while (oldIndex < block.DeleteStartA)
                rows.Add(new DiffRow(left[oldIndex++], right[newIndex++]));

            int oldEnd = oldIndex + block.DeleteCountA;
            int newEnd = newIndex + block.InsertCountB;
            onDifference(left[oldIndex..oldEnd], right[newIndex..newEnd]);
            oldIndex = oldEnd;
            newIndex = newEnd;
        }

        while (oldIndex < left.Length)
            rows.Add(new DiffRow(left[oldIndex++], right[newIndex++]));
    }

    private static void AppendUnpaired(Line[] left, Line[] right, List<DiffRow> rows)
    {
        rows.AddRange(left.Select(line => new DiffRow(line, null)));
        rows.AddRange(right.Select(line => new DiffRow(null, line)));
    }

    private static void PairByPosition(Line[] left, Line[] right, List<DiffRow> rows)
    {
        for (int index = 0; index < Math.Max(left.Length, right.Length); index++)
            rows.Add(new DiffRow(index < left.Length ? left[index] : null,
                index < right.Length ? right[index] : null));
    }
}
