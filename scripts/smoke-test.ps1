<#
.SYNOPSIS
    Starts the real WinTracker.exe, checks that it stays alive, and measures what it costs and what it counts.

.DESCRIPTION
    1. "active": the WinTracker window is in front. Every write of today's file is recorded, so that the
       time counted by the application can be compared with the wall clock.
    2. "no-foreground": every window is minimised and Explorer is stopped, so that Windows reports no
       readable foreground application.
    CPU is the processor time of the process divided by the elapsed time (100 % = one full core).

    The script deletes the WinTracker data of the current user and stops Explorer:
    run it on a CI machine, not on your own computer.
#>
param(
    [Parameter(Mandatory)] [string] $ExePath,
    [string] $Label = 'app',
    [int] $Seconds = 30,
    [string] $OutDir = 'smoke'
)

$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw 'This script erases WinTracker data and stops Explorer: CI only.' }

Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class Win {
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
}
'@

function Get-ForegroundPid {
    [uint32] $id = 0
    [void][Win]::GetWindowThreadProcessId([Win]::GetForegroundWindow(), [ref] $id)
    $id
}

function Get-CountedSeconds([string] $file) {
    try { $apps = [IO.File]::ReadAllText($file) | ConvertFrom-Json } catch { return $null }
    $sum = 0.0
    foreach ($a in $apps) { $sum += [TimeSpan]::Parse($a.TimeElapsed).TotalSeconds }
    $sum
}

function Save-Screenshot([string] $name) {
    $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bmp = [System.Drawing.Bitmap]::new($b.Width, $b.Height)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
    $bmp.Save((Join-Path (Resolve-Path $OutDir) "$Label-$name.png"))
    $g.Dispose(); $bmp.Dispose()
}

New-Item -ItemType Directory -Force $OutDir | Out-Null
$data = Join-Path $env:APPDATA 'WinTracker'
Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue

$app = Start-Process $ExePath -PassThru
$deadline = (Get-Date).AddSeconds(60)
while ($app.MainWindowHandle -eq 0 -and -not $app.HasExited -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 200; $app.Refresh() }
if ($app.HasExited) { throw "$Label exited during startup with code $($app.ExitCode)" }
if ($app.MainWindowHandle -eq 0) { throw "$Label showed no window in 60 s" }
[void][Win]::SetForegroundWindow($app.MainWindowHandle)
Start-Sleep -Seconds 5

# 1. WinTracker in front.
$writes = [System.Collections.Generic.List[object]]::new()
$app.Refresh(); $cpu = $app.TotalProcessorTime; $sw = [Diagnostics.Stopwatch]::StartNew()
$front = Get-ForegroundPid
while ($sw.Elapsed.TotalSeconds -lt $Seconds) {
    $f = Get-ChildItem (Join-Path $data 'logs') -Filter '*database.json' -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($f -and ($writes.Count -eq 0 -or $f.LastWriteTimeUtc -ne $writes[-1].At)) {
        $c = Get-CountedSeconds $f.FullName
        if ($null -ne $c) { $writes.Add([pscustomobject]@{ At = $f.LastWriteTimeUtc; Counted = $c }) }
    }
    Start-Sleep -Milliseconds 250
}
$app.Refresh()
if ($app.HasExited) { throw "$Label crashed with code $($app.ExitCode)" }
$activeCpu = 100 * ($app.TotalProcessorTime - $cpu).TotalSeconds / $sw.Elapsed.TotalSeconds
$handles = $app.HandleCount; $memory = $app.WorkingSet64 / 1MB
Save-Screenshot 'home'

$wall = $null; $counted = $null
if ($writes.Count -ge 2) {
    $wall = ($writes[-1].At - $writes[0].At).TotalSeconds
    $counted = $writes[-1].Counted - $writes[0].Counted
}

# 2. No readable foreground application.
[void][Win]::ShowWindow($app.MainWindowHandle, 6)
Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue
Get-Process | Where-Object { $_.MainWindowHandle -ne 0 } | ForEach-Object { [void][Win]::ShowWindow($_.MainWindowHandle, 6) }
Start-Sleep -Seconds 3
$app.Refresh(); $cpu = $app.TotalProcessorTime; $sw.Restart()
$idlePid = Get-ForegroundPid
Start-Sleep -Seconds $Seconds
$app.Refresh()
if ($app.HasExited) { throw "$Label crashed with code $($app.ExitCode)" }
$idleCpu = 100 * ($app.TotalProcessorTime - $cpu).TotalSeconds / $sw.Elapsed.TotalSeconds

# 3. Normal close.
[void][Win]::ShowWindow($app.MainWindowHandle, 9)
[void]$app.CloseMainWindow()
if (-not $app.WaitForExit(15000)) { $app.Kill(); throw "$Label did not close in 15 s" }

$result = [ordered]@{
    label = $Label; foregroundIsApp = ($front -eq $app.Id); seconds = $Seconds; fileWrites = $writes.Count
    wallSeconds = $wall; countedSeconds = $counted
    errorPercent = if ($wall) { [math]::Round(100 * ($counted - $wall) / $wall, 2) } else { $null }
    activeCpuPercent = [math]::Round($activeCpu, 2)
    idleForegroundPid = $idlePid; idleCpuPercent = [math]::Round($idleCpu, 2)
    handles = $handles; workingSetMB = [math]::Round($memory, 1); exitCode = $app.ExitCode
}
$json = [pscustomobject]$result | ConvertTo-Json -Compress
Add-Content (Join-Path $OutDir 'results.jsonl') $json
"SMOKE $json"
