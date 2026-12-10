using System.Globalization;
using System.Text;

namespace Comparer.Core;

public sealed record Line(int Number, string Text, string Key);
public sealed record Document(string FileName, bool IsCsv, IReadOnlyList<Line> Lines)
{
    public static async Task<Document> ReadAsync(string path)
    {
        string extension = Path.GetExtension(path);
        bool isCsv = extension.Equals(".csv", StringComparison.OrdinalIgnoreCase);
        if (!isCsv && !extension.Equals(".txt", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a .txt or .csv file.");

        byte[] bytes = await File.ReadAllBytesAsync(path).ConfigureAwait(false);
        return Parse(Path.GetFileName(path), Decode(bytes), isCsv);
    }

    public static Document Parse(string fileName, string text, bool isCsv)
    {
        text = text.ReplaceLineEndings("\n");
        char delimiter = isCsv ? FindDelimiter(text) : '\0';
        var lines = new List<Line>();
        int start = 0;
        int lineNumber = 1;
        int recordNumber = 1;
        bool quoted = false;
        bool fieldStart = true;

        for (int index = 0; index < text.Length; index++)
        {
            char c = text[index];
            if (isCsv && c == '"' && (quoted || fieldStart))
            {
                if (quoted && index + 1 < text.Length && text[index + 1] == '"')
                {
                    index++;
                    continue;
                }
                quoted = !quoted;
                fieldStart = false;
            }
            else if (c == '\n')
            {
                lineNumber++;
                if (!quoted)
                {
                    AddRecord(text[start..index]);
                    start = index + 1;
                    recordNumber = lineNumber;
                    fieldStart = true;
                }
            }
            else
            {
                fieldStart = !quoted && c == delimiter;
            }
        }

        if (start < text.Length)
            AddRecord(text[start..]);

        return new Document(fileName, isCsv, lines);

        void AddRecord(string value)
        {
            string key = isCsv ? FirstField(value, delimiter) : value;
            lines.Add(new Line(recordNumber, value, key));
        }
    }

    private static string Decode(ReadOnlySpan<byte> bytes)
    {
        foreach (Encoding encoding in new[] { Encoding.UTF32, new UTF32Encoding(true, true),
                     Encoding.Unicode, Encoding.BigEndianUnicode, Encoding.UTF8 })
        {
            ReadOnlySpan<byte> preamble = encoding.Preamble;
            if (!preamble.IsEmpty && bytes.StartsWith(preamble))
                return encoding.GetString(bytes[preamble.Length..]);
        }

        try
        {
            return new UTF8Encoding(false, true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.ANSICodePage).GetString(bytes);
        }
    }

    private static char FindDelimiter(string text)
    {
        char[] delimiters = [',', ';', '\t'];
        var counts = new int[delimiters.Length];
        bool quoted = false;
        foreach (char c in text)
        {
            if (c == '"')
                quoted = !quoted;
            if (quoted)
                continue;
            if (c == '\n')
                break;
            int index = Array.IndexOf(delimiters, c);
            if (index >= 0)
                counts[index]++;
        }
        return delimiters[Array.IndexOf(counts, counts.Max())];
    }

    private static string FirstField(string record, char delimiter)
    {
        if (!record.StartsWith('"'))
        {
            int end = record.IndexOf(delimiter);
            return end < 0 ? record : record[..end];
        }

        var key = new StringBuilder();
        for (int index = 1; index < record.Length; index++)
        {
            char c = record[index];
            if (c == '"')
            {
                if (index + 1 == record.Length || record[index + 1] != '"')
                    break;
                index++;
            }
            key.Append(c);
        }
        return key.ToString();
    }
}
