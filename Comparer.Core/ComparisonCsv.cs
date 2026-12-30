using System.Globalization;

namespace Comparer.Core;

public static class ComparisonCsv
{
    public static void Write(TextWriter writer, IEnumerable<DiffRow> rows)
    {
        writer.Write("Status,Left line,Left text,Right line,Right text\r\n");
        foreach (var row in rows)
        {
            writer.Write(row.Kind.ToString());
            WriteLine(writer, row.Left);
            WriteLine(writer, row.Right);
            writer.Write("\r\n");
        }
    }

    private static void WriteLine(TextWriter writer, Line? line)
    {
        writer.Write(',');
        if (line is null)
        {
            writer.Write(',');
            return;
        }

        writer.Write(line.Number.ToString(CultureInfo.InvariantCulture));
        writer.Write(",\"");
        writer.Write(line.Text.Replace("\"", "\"\"", StringComparison.Ordinal));
        writer.Write('"');
    }
}
