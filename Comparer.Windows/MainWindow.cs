using System.Drawing.Drawing2D;
using System.Text;
using Comparer.Core;

namespace Comparer.Windows;

internal sealed class MainWindow : Form
{
    internal static readonly Color Ink = Color.FromArgb(34, 27, 60);
    internal static readonly Color Muted = Color.FromArgb(89, 80, 117);
    internal static readonly Color Border = Color.FromArgb(209, 199, 231);
    internal static readonly Color Paper = Color.FromArgb(252, 249, 255);
    internal static readonly Color Lavender = Color.FromArgb(241, 234, 252);
    internal static readonly Color Accent = Color.FromArgb(86, 61, 163);

    private readonly FilePicker left = new("Left file");
    private readonly FilePicker right = new("Right file");
    private readonly Button compare = MakeButton("Compare", primary: true);
    private readonly Button sortBoth = MakeButton("Sort both A–Z");
    private readonly Button export = MakeButton("Export CSV…");
    private readonly Label summary = MakeLabel("Choose a file on each side.", color: Muted);
    private readonly CheckBox changes = new() { Text = "Changes only", AutoSize = true };
    private readonly CheckBox headers = new() { Text = "CSV has headers", AutoSize = true, Checked = true };
    private readonly CheckBox columnA = new() { Text = "CSV column A only", AutoSize = true };
    private readonly Label leftName = MakeLabel("Left file", bold: true);
    private readonly Label rightName = MakeLabel("Right file", bold: true);
    private readonly Button leftSort = MakeButton("Sort A–Z");
    private readonly Button rightSort = MakeButton("Sort A–Z");
    private readonly DiffGrid grid = new();
    private readonly Label status = MakeLabel("Sorting changes the view only. Double-click a row for details.", color: Muted);
    private Comparison? result;
    private bool busy;

    public MainWindow()
    {
        Text = "COMPARER";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(820, 540);
        ClientSize = new Size(1060, 700);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 10);
        ForeColor = Ink;
        BackColor = Paper;

        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5,
            Padding = new Padding(22, 0, 22, 14)
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, 112));
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, 112));
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        Controls.Add(content);
        content.Controls.Add(new Banner(), 0, 0);

        var files = TwoColumns();
        left.Margin = new Padding(0, 0, 8, 0);
        right.Margin = new Padding(8, 0, 0, 0);
        files.Controls.Add(left, 0, 0);
        files.Controls.Add(right, 1, 0);
        content.Controls.Add(files, 0, 1);

        var toolbar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 6, Margin = Padding.Empty };
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        compare.Width = 130;
        compare.Height = 36;
        compare.Margin = new Padding(0, 0, 12, 0);
        compare.Anchor = AnchorStyles.Left;
        sortBoth.Width = 117;
        sortBoth.Height = 36;
        sortBoth.Margin = new Padding(0, 0, 12, 0);
        sortBoth.Anchor = AnchorStyles.Left;
        changes.Anchor = AnchorStyles.Right;
        headers.Anchor = AnchorStyles.Right;
        columnA.Anchor = AnchorStyles.Right;
        toolbar.Controls.Add(compare, 0, 0);
        toolbar.Controls.Add(sortBoth, 1, 0);
        toolbar.Controls.Add(summary, 2, 0);
        toolbar.Controls.Add(headers, 3, 0);
        toolbar.Controls.Add(columnA, 4, 0);
        toolbar.Controls.Add(changes, 5, 0);
        content.Controls.Add(toolbar, 0, 2);

        var outputBorder = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(1), BackColor = Border };
        var output = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, BackColor = Paper };
        output.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        output.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var columnHeaders = TwoColumns();
        columnHeaders.BackColor = Lavender;
        columnHeaders.Controls.Add(MakeColumnHeader(leftName, leftSort), 0, 0);
        columnHeaders.Controls.Add(MakeColumnHeader(rightName, rightSort), 1, 0);
        output.Controls.Add(columnHeaders, 0, 0);
        output.Controls.Add(grid, 0, 1);
        outputBorder.Controls.Add(output);
        content.Controls.Add(outputBorder, 0, 3);
        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        export.Width = 119;
        export.Margin = new Padding(12, 0, 0, 0);
        export.Anchor = AnchorStyles.Right;
        footer.Controls.Add(status, 0, 0);
        footer.Controls.Add(export, 1, 0);
        content.Controls.Add(footer, 0, 4);

        compare.Click += async (_, _) => await CompareAsync();
        sortBoth.Click += async (_, _) =>
        {
            bool sorted = !(left.Sorted && right.Sorted);
            left.SetSort(sorted);
            right.SetSort(sorted);
            await CompareAsync();
        };
        export.Click += async (_, _) => await ExportAsync();
        left.FileChosen += async path => await LoadAsync(left, path);
        right.FileChosen += async path => await LoadAsync(right, path);
        leftSort.Click += async (_, _) => await ToggleSortAsync(left);
        rightSort.Click += async (_, _) => await ToggleSortAsync(right);
        headers.CheckedChanged += RefreshComparison;
        columnA.CheckedChanged += RefreshComparison;
        changes.CheckedChanged += (_, _) => Display();
        AcceptButton = compare;
        UpdateControls();
    }

    private async Task LoadAsync(FilePicker picker, string path)
    {
        if (busy)
            return;
        SetBusy(true);
        try
        {
            var document = await Document.ReadAsync(path);
            picker.SetFile(document, path);
            result = null;
            grid.ShowRows([]);
            summary.Text = left.Document is not null && right.Document is not null
                ? "Both files are ready." : "Choose a file on the other side.";
            status.ForeColor = Muted;
            status.Text = "Sorting changes the view only. Double-click a row for details.";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            status.ForeColor = Color.Maroon;
            status.Text = $"Could not open {Path.GetFileName(path)}. {error.Message}";
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task ToggleSortAsync(FilePicker picker)
    {
        picker.SetSort(!picker.Sorted);
        UpdateControls();
        if (left.Document is not null && right.Document is not null)
            await CompareAsync();
    }

    private async void RefreshComparison(object? sender, EventArgs args)
    {
        if (result is not null)
            await CompareAsync();
    }

    private async Task CompareAsync()
    {
        if (busy || left.Document is not { } oldFile || right.Document is not { } newFile)
            return;
        var sortLeft = left.Sorted;
        var sortRight = right.Sorted;
        var hasHeaders = headers.Checked;
        var columnAOnly = columnA.Checked;
        SetBusy(true);
        summary.Text = "Comparing files…";
        try
        {
            result = await Task.Run(() =>
                Comparison.Create(oldFile, newFile, sortLeft, sortRight, hasHeaders, columnAOnly));
            Display();
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void Display()
    {
        if (result is null)
            return;
        summary.Text = result is { Added: 0, Removed: 0, Changed: 0 }
            ? "No differences found."
            : $"{result.Removed:N0} removed  ·  {result.Added:N0} added  ·  {result.Changed:N0} changed";
        grid.ShowRows(changes.Checked
            ? result.Rows.Where(row => row.Kind != Difference.Equal).ToArray()
            : result.Rows);
    }

    private async Task ExportAsync()
    {
        if (busy || result is null)
            return;

        using var dialog = new SaveFileDialog
        {
            Title = "Export comparison",
            Filter = "CSV files (*.csv)|*.csv",
            DefaultExt = "csv",
            FileName = "comparison.csv",
            RestoreDirectory = true
        };
        dialog.FileOk += (_, args) =>
        {
            string destination = Path.GetFullPath(dialog.FileName);
            if (!string.Equals(destination, left.FilePath, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(destination, right.FilePath, StringComparison.OrdinalIgnoreCase))
                return;

            args.Cancel = true;
            MessageBox.Show(this, "Choose a different file name to keep the original file.",
                dialog.Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        var rows = grid.DisplayedRows;
        string path = dialog.FileName;
        SetBusy(true);
        status.ForeColor = Muted;
        status.Text = "Exporting comparison…";
        try
        {
            await Task.Run(() => SaveCsv(path, rows));
            status.Text = $"Exported {rows.Count:N0} {(rows.Count == 1 ? "row" : "rows")} to {Path.GetFileName(path)}.";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            status.ForeColor = Color.Maroon;
            status.Text = $"Could not export {Path.GetFileName(path)}. {error.Message}";
        }
        finally
        {
            SetBusy(false);
        }
    }

    private static void SaveCsv(string path, IReadOnlyList<DiffRow> rows)
    {
        string folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        string temporaryPath = Path.Combine(folder, Path.GetRandomFileName());
        var output = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write);
        try
        {
            using (output)
            using (var writer = new StreamWriter(output, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true)))
                ComparisonCsv.Write(writer, rows);
            File.Move(temporaryPath, path, overwrite: true);
        }
        catch
        {
            File.Delete(temporaryPath);
            throw;
        }
    }

    private void SetBusy(bool value)
    {
        busy = value;
        UseWaitCursor = value;
        UpdateControls();
    }

    private void UpdateControls()
    {
        left.Enabled = right.Enabled = !busy;
        compare.Enabled = sortBoth.Enabled = !busy && left.Document is not null && right.Document is not null;
        sortBoth.Text = left.Sorted && right.Sorted ? "Undo both sorts" : "Sort both A–Z";
        changes.Enabled = export.Enabled = !busy && result is not null;
        headers.Visible = columnA.Visible = left.Document?.IsCsv == true || right.Document?.IsCsv == true;
        headers.Enabled = columnA.Enabled = !busy;
        UpdateSide(left, leftName, leftSort);
        UpdateSide(right, rightName, rightSort);
    }

    private void UpdateSide(FilePicker picker, Label name, Button sort)
    {
        name.Text = picker.Document?.FileName ?? picker.Side;
        sort.Enabled = !busy && picker.Document is not null;
        sort.Text = picker.Sorted ? "Undo sort" : "Sort A–Z";
        sort.AccessibleName = $"{sort.Text} — {picker.Side}";
    }

    private static TableLayoutPanel TwoColumns()
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        return panel;
    }

    private static Control MakeColumnHeader(Label name, Button button)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2,
            Margin = new Padding(0, 0, 1, 0), Padding = new Padding(11, 0, 7, 0)
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        button.Anchor = AnchorStyles.Right;
        panel.Controls.Add(name, 0, 0);
        panel.Controls.Add(button, 1, 0);
        return panel;
    }

    internal static Label MakeLabel(string text, bool bold = false, Color? color = null) => new()
    {
        Text = text, TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill,
        AutoEllipsis = true, Margin = Padding.Empty, ForeColor = color ?? Ink,
        Font = new Font("Segoe UI", 10, bold ? FontStyle.Bold : FontStyle.Regular)
    };

    internal static Button MakeButton(string text, bool primary = false)
    {
        var button = new Button
        {
            Text = text, FlatStyle = FlatStyle.Flat, Size = new Size(94, 30),
            BackColor = primary ? Accent : Paper, ForeColor = primary ? Color.White : Ink,
            Font = new Font("Segoe UI", 9, FontStyle.Bold), UseVisualStyleBackColor = false
        };
        button.FlatAppearance.BorderColor = primary ? Accent : Border;
        button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(71, 48, 145) : Lavender;
        return button;
    }

    private sealed class Banner : TableLayoutPanel
    {
        public Banner()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            Margin = new Padding(0, 0, 0, 12);
            Padding = new Padding(20, 6, 12, 7);
            BackColor = Lavender;
            ColumnCount = RowCount = 2;
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 154));
            RowStyles.Add(new RowStyle(SizeType.Percent, 66));
            RowStyles.Add(new RowStyle(SizeType.Percent, 34));

            var title = MakeLabel("COMPARER", true);
            title.Font = new Font("Segoe UI", 32, FontStyle.Bold);
            var subtitle = MakeLabel("Compare two TXT or CSV files", color: Muted);
            subtitle.Font = new Font("Segoe UI", 13);
            subtitle.TextAlign = ContentAlignment.TopLeft;
            var mascot = new Mascot();
            Controls.Add(title, 0, 0);
            Controls.Add(subtitle, 0, 1);
            Controls.Add(mascot, 1, 0);
            SetRowSpan(mascot, 2);
        }
    }

    private sealed class Mascot : Control
    {
        public Mascot()
        {
            DoubleBuffered = ResizeRedraw = true;
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (ClientSize.Width == 0 || ClientSize.Height == 0)
                return;

            // Leave room for the tilted pages, feet, and antialiased outlines.
            const float artWidth = 144;
            const float artHeight = 90;
            float scale = Math.Min(ClientSize.Width / artWidth, ClientSize.Height / artHeight);
            var g = e.Graphics;
            GraphicsState drawing = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform((ClientSize.Width - artWidth * scale) / 2 + 4 * scale,
                (ClientSize.Height - artHeight * scale) / 2 + 4 * scale);
            g.ScaleTransform(scale, scale);
            using var ink = new Pen(Accent, 2.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var paper = new SolidBrush(Color.FromArgb(255, 252, 255));
            using var tint = new SolidBrush(Color.FromArgb(215, 200, 249));
            using var eye = new SolidBrush(Ink);
            DrawPage(1, 2, -9);
            DrawPage(79, 10, 9);

            g.DrawLine(ink, 62, 43, 51, 56);
            g.FillEllipse(tint, 54, 20, 28, 28);
            g.DrawEllipse(ink, 54, 20, 28, 28);
            g.DrawArc(Pens.White, 58, 24, 20, 20, 195, 135);
            g.Restore(drawing);

            void DrawPage(float x, float y, float rotation)
            {
                GraphicsState state = g.Save();
                g.TranslateTransform(x + 28, y + 32);
                g.RotateTransform(rotation);
                PointF[] page = [new(-25, -30), new(10, -30), new(25, -15), new(25, 29), new(-25, 29)];
                g.FillPolygon(paper, page);
                g.DrawPolygon(ink, page);
                g.DrawLines(ink, [new PointF(10, -29), new(10, -15), new(24, -15)]);
                g.FillEllipse(eye, -12, -5, 4, 5);
                g.FillEllipse(eye, 7, -5, 4, 5);
                g.DrawArc(ink, -5, -2, 9, 7, 5, 170);
                g.DrawLine(ink, -14, 13, 12, 13);
                g.DrawLine(ink, -14, 20, 4, 20);
                g.DrawLines(ink, [new PointF(-12, 29), new(-12, 38), new(-17, 38)]);
                g.DrawLines(ink, [new PointF(12, 29), new(12, 38), new(17, 38)]);
                g.Restore(state);
            }
        }
    }
}

internal sealed class FilePicker : TableLayoutPanel
{
    private readonly Label fileName = MainWindow.MakeLabel("Drop a TXT or CSV file here", bold: true);
    private readonly Label hint = MainWindow.MakeLabel("Or choose a file from Windows", color: MainWindow.Muted);
    private readonly ToolTip tooltip = new();
    private readonly Button browse = MainWindow.MakeButton("Browse…");

    public FilePicker(string side)
    {
        Side = side;
        Dock = DockStyle.Fill;
        RowCount = 2;
        ColumnCount = 1;
        RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(MainWindow.MakeLabel(side, bold: true), 0, 0);

        var drop = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2,
            Margin = Padding.Empty, Padding = new Padding(14, 12, 14, 12),
            BackColor = Color.FromArgb(247, 242, 255)
        };
        drop.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        drop.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        drop.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        drop.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        drop.Paint += (_, args) =>
        {
            using var pen = new Pen(MainWindow.Border) { DashStyle = DashStyle.Dash };
            args.Graphics.DrawRectangle(pen, 0, 0, drop.Width - 1, drop.Height - 1);
        };
        browse.Anchor = AnchorStyles.Right;
        browse.AccessibleName = $"Browse — {side}";
        drop.Controls.Add(fileName, 0, 0);
        drop.Controls.Add(hint, 0, 1);
        drop.Controls.Add(browse, 1, 0);
        drop.SetRowSpan(browse, 2);
        Controls.Add(drop, 0, 1);

        browse.Click += (_, _) =>
        {
            using var dialog = new OpenFileDialog
            {
                Title = $"Choose {Side.ToLowerInvariant()}",
                Filter = "Text and CSV files (*.txt;*.csv)|*.txt;*.csv",
                CheckFileExists = true,
                RestoreDirectory = true
            };
            if (dialog.ShowDialog(this) == DialogResult.OK)
                FileChosen?.Invoke(dialog.FileName);
        };
        foreach (Control target in new Control[] { drop, fileName, hint, browse })
        {
            target.AllowDrop = true;
            target.DragEnter += (_, args) =>
            {
                args.Effect = SingleFile(args) is null ? DragDropEffects.None : DragDropEffects.Copy;
                if (args.Effect == DragDropEffects.Copy)
                    drop.BackColor = MainWindow.Lavender;
            };
            target.DragLeave += (_, _) => drop.BackColor = Color.FromArgb(247, 242, 255);
            target.DragDrop += (_, args) =>
            {
                drop.BackColor = Color.FromArgb(247, 242, 255);
                if (SingleFile(args) is { } path)
                    FileChosen?.Invoke(path);
            };
        }
    }

    public string Side { get; }
    public Document? Document { get; private set; }
    public string? FilePath { get; private set; }
    public bool Sorted { get; private set; }
    public event Action<string>? FileChosen;

    internal void SetSort(bool sorted) => Sorted = sorted;

    public void SetFile(Document document, string path)
    {
        FilePath = Path.GetFullPath(path);
        Document = document;
        Sorted = false;
        fileName.Text = document.FileName;
        hint.Text = document.IsCsv ? $"{document.Lines.Count:N0} records" : $"{document.Lines.Count:N0} lines";
        tooltip.SetToolTip(fileName, path);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            tooltip.Dispose();
        base.Dispose(disposing);
    }

    private static string? SingleFile(DragEventArgs args) =>
        args.Data?.GetData(DataFormats.FileDrop) is string[] { Length: 1 } paths ? paths[0] : null;
}
