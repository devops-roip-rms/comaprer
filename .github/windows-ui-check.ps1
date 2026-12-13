$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms
Add-Type @'
using System;
using System.Runtime.InteropServices;

public static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int command);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr hWnd, int x, int y, int width, int height, bool repaint);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(int flags, int dx, int dy, int data, UIntPtr extra);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hWnd, out Rect rect);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr hWnd, ref Point point);
}
'@

function Wait-For($description, $probe) {
    $deadline = [DateTime]::UtcNow.AddSeconds(15)
    do {
        $value = & $probe
        if ($value) { return $value }
        Start-Sleep -Milliseconds 120
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Timed out waiting for $description"
}

function Find-Control($root, $name) {
    $condition = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty, $name)
    $root.FindFirst([Windows.Automation.TreeScope]::Descendants, $condition)
}

function Click-Control($element) {
    $bounds = $element.Current.BoundingRectangle
    if ($bounds.IsEmpty -or -not $element.Current.IsEnabled) {
        throw "Control is not clickable: $($element.Current.Name)"
    }
    if (-not [Native]::SetCursorPos([int]($bounds.X + $bounds.Width / 2), [int]($bounds.Y + $bounds.Height / 2))) {
        throw 'Could not position the mouse on the Windows desktop'
    }
    [Native]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero)
    [Native]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero)
}

function Open-File($side, $path) {
    $browse = Wait-For "$side Browse button" {
        $element = Find-Control $window "Browse $([char]0x2014) $side file"
        if ($element) { $element } else {
            $toolbarButtons = $window.FindAll([Windows.Automation.TreeScope]::Descendants,
                [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty, "Browse$([char]0x2026)"))
            if ($toolbarButtons.Count -eq 2) { $toolbarButtons[([int]($side -eq 'Right'))] }
        }
    }
    Click-Control $browse
    $dialog = Wait-For "$side file chooser" {
        Find-Control ([Windows.Automation.AutomationElement]::RootElement) "Choose $($side.ToLowerInvariant()) file"
    }
    $edit = Wait-For 'file name box' {
        $edits = $dialog.FindAll([Windows.Automation.TreeScope]::Descendants,
            [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty,
                [Windows.Automation.ControlType]::Edit))
        foreach ($candidate in $edits) {
            if ($candidate.Current.Name -like 'File name*' -or $candidate.Current.AutomationId -eq '1001') {
                return $candidate
            }
        }
    }
    $edit.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($path)
    Click-Control (Wait-For 'Open button' { Find-Control $dialog 'Open' })
    $null = Wait-For 'selected file to appear' { Find-Control $window ([IO.Path]::GetFileName($path)) }
}

function Capture-Mascot($label) {
    Start-Sleep -Milliseconds 450
    $rect = New-Object Native+Rect
    $point = New-Object Native+Point
    if (-not [Native]::GetClientRect($handle, [ref]$rect) -or -not [Native]::ClientToScreen($handle, [ref]$point)) {
        throw 'Could not measure COMPARER client area'
    }
    $image = [Drawing.Bitmap]::new($rect.Right, $rect.Bottom)
    try {
        $graphics = [Drawing.Graphics]::FromImage($image)
        try {
            $graphics.CopyFromScreen($point.X, $point.Y, 0, 0, $image.Size)
        } finally {
            $graphics.Dispose()
        }
        $image.Save((Join-Path $captures "$label.png"), [Drawing.Imaging.ImageFormat]::Png)
        $ink = [Drawing.Color]::FromArgb(86, 61, 163).ToArgb()
        $pixels = [Collections.Generic.List[string]]::new()
        $leftmost = $rect.Right
        $rightmost = $topmost = 0
        $topmost = 110
        $bottommost = 0
        for ($x = 0; $x -lt $rect.Right; $x++) {
            for ($y = 0; $y -lt 105; $y++) {
                if ($image.GetPixel($x, $y).ToArgb() -eq $ink) {
                    $leftmost = [Math]::Min($x, $leftmost)
                    $rightmost = [Math]::Max($x, $rightmost)
                    $topmost = [Math]::Min($y, $topmost)
                    $bottommost = [Math]::Max($y, $bottommost)
                    $pixels.Add("$($rect.Right - 1 - $x),$y")
                }
            }
        }
        if ($pixels.Count -lt 400 -or $rightmost - $leftmost -lt 100 -or $bottommost - $topmost -lt 55 -or
            $leftmost -lt $rect.Right - 200 -or $rightmost -gt $rect.Right - 20 -or $topmost -le 2 -or $bottommost -ge 100) {
            throw "Missing, clipped, or misplaced mascot in $label. Matched $($pixels.Count) pixels at ($leftmost,$topmost)-($rightmost,$bottommost) in $($rect.Right)x$($rect.Bottom)."
        }
        Write-Host "::notice::PASS ${label}: $($rect.Right)x$($rect.Bottom), $($pixels.Count) artwork pixels."
        return ($pixels -join ';')
    } finally {
        $image.Dispose()
    }
}

$null = [Native]::SetProcessDPIAware()
$executable = (Resolve-Path artifacts/windows-x64/COMPARER.exe).Path
$captures = (New-Item -ItemType Directory -Force artifacts/windows-ui-captures).FullName
$inputs = (New-Item -ItemType Directory -Force artifacts/windows-ui-inputs).FullName
$leftCsv = Join-Path $inputs 'before.csv'
$rightCsv = Join-Path $inputs 'after.csv'
[IO.File]::WriteAllText($leftCsv, "name,description`nSame,before`nOld,unchanged`n")
[IO.File]::WriteAllText($rightCsv, "name,description`nSame,after`nNew,unchanged`n")
$oldHashes = (Get-FileHash $leftCsv, $rightCsv).Hash
$app = Start-Process -FilePath $executable -PassThru
try {
    $handle = Wait-For 'COMPARER window' {
        $app.Refresh()
        if ($app.HasExited) { throw "COMPARER exited with code $($app.ExitCode)" }
        $candidate = $app.MainWindowHandle
        if ($candidate -ne [IntPtr]::Zero) { $candidate }
    }
    $null = [Native]::SetForegroundWindow($handle)
    $window = [Windows.Automation.AutomationElement]::FromHandle($handle)

    $screen = [Windows.Forms.Screen]::PrimaryScreen.WorkingArea
    $largeWidth = [Math]::Min(1270, $screen.Width - 24)
    $largeHeight = [Math]::Min(740, $screen.Height - 24)
    foreach ($size in @(820, 900, $largeWidth, 850, $largeWidth, 820)) {
        if (-not [Native]::MoveWindow($handle, $screen.X + 10, $screen.Y + 10, $size, $largeHeight, $true)) {
            throw "Could not resize window to $size"
        }
        $fingerprint = Capture-Mascot "resize-$size"
        if ($null -eq $baseline) { $baseline = $fingerprint }
        if ($fingerprint -cne $baseline) { throw "Artwork pixels changed when window was resized to $size" }
    }
    $null = [Native]::ShowWindow($handle, 3)
    $null = Wait-For 'maximized window' { [Native]::IsZoomed($handle) }
    if ((Capture-Mascot 'maximized') -cne $baseline) { throw 'Artwork changed when maximized' }
    $null = [Native]::ShowWindow($handle, 6)
    $null = Wait-For 'minimized window' { [Native]::IsIconic($handle) }
    $null = [Native]::ShowWindow($handle, 9)
    if ((Capture-Mascot 'restored') -cne $baseline) { throw 'Artwork changed after minimize and restore' }

    Open-File Left $leftCsv
    Open-File Right $rightCsv
    Click-Control (Wait-For 'Compare button' { Find-Control $window 'Compare' })
    $separator = "  $([char]0x00B7)  "
    $full = "1 removed${separator}1 added${separator}1 changed"
    $projected = "1 removed${separator}1 added${separator}0 changed"
    $null = Wait-For 'whole CSV comparison to show the column B change' { Find-Control $window $full }
    Write-Host "::notice::PASS checkbox off: $full"
    $checkbox = Wait-For 'CSV column A only checkbox' { Find-Control $window 'CSV column A only' }
    Click-Control $checkbox
    $null = Wait-For 'column A comparison to ignore the column B change' { Find-Control $window $projected }
    Write-Host "::notice::PASS checkbox on: $projected"
    Click-Control $checkbox
    $null = Wait-For 'the whole CSV diff to come back after unchecking' { Find-Control $window $full }
    if (Compare-Object $oldHashes (Get-FileHash $leftCsv, $rightCsv).Hash) {
        throw 'Comparison modified a CSV input'
    }
    Write-Host '::notice::PASS checkbox disabled again and original CSV hashes unchanged.'
} finally {
    if (-not $app.HasExited) {
        $null = $app.CloseMainWindow()
        if (-not $app.WaitForExit(2000)) { Stop-Process -Id $app.Id }
    }
}
