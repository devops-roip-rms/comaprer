# COMPARER

COMPARER is a Windows desktop utility for comparing two local TXT or CSV files. Browse to a file or drag it onto either side, then select **Compare**. The two columns scroll together, and **Changes only** hides unchanged rows. Double-click a row to read or copy its full text.

Download `COMPARER.exe` from [GitHub Releases](https://github.com/devops-roip-rms/comaprer/releases/latest) and run it on 64-bit Windows.

**Sort both A–Z** sorts both sides together. Each side also has its own **Sort A–Z** button. TXT is sorted by line and CSV by its first column. **CSV has headers** keeps the first CSV record at the top. Clear it for files without a header. Line numbers refer to the original files, and sorting only affects the comparison view. The app opens files read-only.

CSV accepts comma, semicolon, and tab delimiters and supports quoted multiline records. The app reads UTF-8 and BOM-marked Unicode, with the system ANSI code page as a fallback.

Select **CSV column A only** to show and compare just the first field of each CSV record. The option is available when either file is a CSV. If the other file is a TXT, each text line is compared as a whole.

Select **Export CSV** to save the comparison in its current order and with the active filters. The UTF-8 report includes each row's status, original line numbers, and text from each side. If the filter leaves zero rows, the report contains the column headers.

## Build the Windows executable

With the .NET 10 SDK installed, run from the repository root:

```sh
dotnet restore Comparer.Windows --locked-mode
dotnet publish Comparer.Windows -c Release --no-restore -o artifacts/windows-x64
```

Open `artifacts/windows-x64/COMPARER.exe` on 64-bit Windows. The published executable includes the .NET runtime.
