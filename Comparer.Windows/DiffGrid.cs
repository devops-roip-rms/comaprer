using System.Drawing.Drawing2D;
using Comparer.Core;

namespace Comparer.Windows;

internal sealed class DiffGrid : DataGridView
{
    private static readonly Color RemovedPaper = Color.FromArgb(252, 229, 236);
    private static readonly Color AddedPaper = Color.FromArgb(224, 246, 232);
    private static readonly Color RemovedInk = Color.FromArgb(143, 38, 64);
    private static readonly Color AddedInk = Color.FromArgb(27, 103, 61);
    private static readonly Color RemovedHighlight = Color.FromArgb(249, 194, 207);
    private static readonly Color AddedHighlight = Color.FromArgb(176, 230, 196);
    private static readonly TextFormatFlags TextFlags =
        TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
        TextFormatFlags.NoPadding | TextFormatFlags.PreserveGraphicsClipping;

    private readonly Font textFont = new("Consolas", 10);
    private IReadOnlyList<DiffRow> rows = [];

    public DiffGrid()
    {
        Margin = Padding.Empty;
        Dock = DockStyle.Fill;
        DoubleBuffered = true;
        VirtualMode = true;
        ReadOnly = true;
        AllowUserToAddRows = AllowUserToDeleteRows = AllowUserToResizeRows = AllowUserToResizeColumns = false;
        ColumnHeadersVisible = RowHeadersVisible = false;
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        RowTemplate.Height = 27;
        BorderStyle = BorderStyle.None;
        CellBorderStyle = DataGridViewCellBorderStyle.None;
        SelectionMode = DataGridViewSelectionMode.CellSelect;
        MultiSelect = false;
        BackgroundColor = MainWindow.Paper;
        ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText;
        AccessibleName = "Side-by-side file differences";
        Columns.Add(new DataGridViewTextBoxColumn { Name = "Left", HeaderText = "Left file", SortMode = DataGridViewColumnSortMode.NotSortable });
        Columns.Add(new DataGridViewTextBoxColumn { Name = "Right", HeaderText = "Right file", SortMode = DataGridViewColumnSortMode.NotSortable });
        CellValueNeeded += (_, args) => args.Value = GetLine(args.RowIndex, args.ColumnIndex)?.Text;
        CellDoubleClick += (_, args) => ShowDetails(args.RowIndex);
        KeyDown += (_, args) =>
        {
            if (args.KeyCode != Keys.Enter || CurrentCell is null)
                return;
            args.Handled = args.SuppressKeyPress = true;
            ShowDetails(CurrentCell.RowIndex);
        };
    }

    public IReadOnlyList<DiffRow> DisplayedRows => rows;

    public void ShowRows(IReadOnlyList<DiffRow> next)
    {
        rows = next;
        RowCount = rows.Count;
        ClearSelection();
        Invalidate();
    }

    protected override void OnCellPainting(DataGridViewCellPaintingEventArgs args)
    {
        if (args.RowIndex < 0 || args.ColumnIndex < 0 || args.RowIndex >= rows.Count ||
            args.Graphics is not { } graphics)
        {
            base.OnCellPainting(args);
            return;
        }

        var row = rows[args.RowIndex];
        bool isLeft = args.ColumnIndex == 0;
        var line = isLeft ? row.Left : row.Right;
        var other = isLeft ? row.Right : row.Left;
        var bounds = args.CellBounds;
        bool changed = row.Kind != Difference.Equal;
        Color background = line is null ? MainWindow.Lavender :
            changed ? (isLeft ? RemovedPaper : AddedPaper) : MainWindow.Paper;
        Color marker = isLeft ? RemovedInk : AddedInk;
        using var fill = new SolidBrush(background);
        graphics.FillRectangle(fill, bounds);
        if (line is null)
        {
            using var hatch = new HatchBrush(HatchStyle.LightUpwardDiagonal, MainWindow.Border, background);
            graphics.FillRectangle(hatch, bounds);
        }
        else
        {
            int gutter = Math.Max(50, TextRenderer.MeasureText(graphics, line.Number.ToString(), textFont,
                Size.Empty, TextFlags).Width + 16);
            var numberBounds = new Rectangle(bounds.X + 8, bounds.Y, gutter - 12, bounds.Height);
            TextRenderer.DrawText(graphics, line.Number.ToString(), textFont, numberBounds, MainWindow.Muted,
                TextFlags | TextFormatFlags.Right);
            int x = bounds.X + gutter;
            if (changed)
            {
                TextRenderer.DrawText(graphics, isLeft ? "−" : "+", textFont,
                    new Rectangle(x, bounds.Y, 16, bounds.Height), marker, TextFlags);
            }

            var textBounds = new Rectangle(x + 19, bounds.Y, Math.Max(0, bounds.Right - x - 26), bounds.Height);
            PaintText(graphics, textBounds, VisibleText(line.Text), other is not null && changed ? VisibleText(other.Text) : null,
                isLeft ? RemovedHighlight : AddedHighlight);
        }

        using var border = new Pen(MainWindow.Border);
        graphics.DrawLine(border, bounds.Left, bounds.Bottom - 1, bounds.Right, bounds.Bottom - 1);
        if (isLeft)
            graphics.DrawLine(border, bounds.Right - 1, bounds.Top, bounds.Right - 1, bounds.Bottom);
        if (Focused && (args.State & DataGridViewElementStates.Selected) != 0)
            ControlPaint.DrawFocusRectangle(graphics, Rectangle.Inflate(bounds, -2, -2), MainWindow.Ink, background);
        args.Handled = true;
    }

    private void PaintText(Graphics graphics, Rectangle bounds, string text, string? other, Color highlight)
    {
        if (bounds.Width <= 0)
            return;

        if (other is not null)
        {
            int prefix = 0;
            while (prefix < text.Length && prefix < other.Length && text[prefix] == other[prefix])
                prefix++;
            int end = text.Length;
            int otherEnd = other.Length;
            while (end > prefix && otherEnd > prefix && text[end - 1] == other[otherEnd - 1])
            {
                end--;
                otherEnd--;
            }

            // Measure a bounded prefix. Anything past the viewport is available in the row details.
            int visibleLimit = Math.Min(text.Length, bounds.Width);
            int startX = Measure(text[..Math.Min(prefix, visibleLimit)]);
            int endX = Measure(text[..Math.Min(end, visibleLimit)]);
            int width = Math.Min(endX, bounds.Width) - startX;
            if (width > 0)
            {
                using var tint = new SolidBrush(highlight);
                graphics.FillRectangle(tint, bounds.X + startX, bounds.Y + 4, width, bounds.Height - 8);
            }
        }

        TextRenderer.DrawText(graphics, text, textFont, bounds, MainWindow.Ink, TextFlags | TextFormatFlags.EndEllipsis);

        int Measure(string value) => value.Length == 0 ? 0 :
            TextRenderer.MeasureText(graphics, value, textFont, Size.Empty, TextFlags).Width;
    }

    private Line? GetLine(int row, int column)
    {
        if (row < 0 || row >= rows.Count)
            return null;
        return column == 0 ? rows[row].Left : rows[row].Right;
    }

    private static string VisibleText(string value) => value.Replace("\n", " ↵ ").Replace("\t", " ⇥ ").Replace('\0', '�');

    private void ShowDetails(int rowIndex)
    {
        if (rowIndex < 0 || rowIndex >= rows.Count)
            return;

        using var dialog = new Form
        {
            Text = "Row details", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(840, 300), MinimizeBox = false, ShowInTaskbar = false,
            BackColor = MainWindow.Paper
        };
        var panes = new TableLayoutPanel { ColumnCount = 2, RowCount = 2, Dock = DockStyle.Fill, Padding = new Padding(10) };
        panes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        panes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        panes.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        panes.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        dialog.Controls.Add(panes);
        for (int column = 0; column < 2; column++)
        {
            var line = GetLine(rowIndex, column);
            string side = column == 0 ? "Left" : "Right";
            string title = line is null ? $"{side} · No matching row" : $"{side} · Line {line.Number}";
            panes.Controls.Add(MainWindow.MakeLabel(title, true), column, 0);
            panes.Controls.Add(new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, WordWrap = false,
                ScrollBars = ScrollBars.Both, Text = line?.Text.ReplaceLineEndings(Environment.NewLine) ?? "",
                Font = textFont, AccessibleName = title
            }, column, 1);
        }
        dialog.ShowDialog(this);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            textFont.Dispose();
        base.Dispose(disposing);
    }
}
