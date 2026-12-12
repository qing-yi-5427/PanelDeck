#requires -Version 7.0
# Read-only soak test. The phone stays in its existing power and brightness configuration.
param(
    [Parameter(Mandatory)][string]$Serial,
    [Parameter(Mandatory)][string]$OutputFile,
    [ValidateRange(1,1440)][int]$Minutes = 480,
    [ValidateRange(5,600)][int]$IntervalSeconds = 60,
    [string]$Adb = 'adb.exe'
)
$ErrorActionPreference = 'Stop'
$target = [IO.Path]::GetFullPath($OutputFile, $PWD.ProviderPath)
if (Test-Path -LiteralPath $target) { throw 'Select a new CSV path to preserve previous results.' }
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target)) | Out-Null
$package = 'com.paneldeck.aida'
function Read-PanelField([string]$Source,[string]$Pattern) {
    $match = [regex]::Match($Source, $Pattern)
    if ($match.Success) { return $match.Groups[1].Value }
    return $null
}
$timer = [Diagnostics.Stopwatch]::StartNew()
$next = 0
do {
    $delay = $next - $timer.Elapsed.TotalSeconds
    if ($delay -gt 0) { Start-Sleep -Seconds $delay }
    $battery = (& $Adb -s $Serial shell dumpsys battery 2>$null | Out-String)
    $service = (& $Adb -s $Serial shell dumpsys activity service "$package/.DesktopLinkService" 2>$null | Out-String)
    $process = (& $Adb -s $Serial shell pidof $package 2>$null | Out-String).Trim()
    $temp = Read-PanelField $battery '(?m)^\s*temperature:\s*(\d+)'
    $level = Read-PanelField $battery '(?m)^\s*level:\s*(\d+)'
    [pscustomobject]@{
        At = [DateTimeOffset]::Now.ToString('o')
        Seconds = [Math]::Round($timer.Elapsed.TotalSeconds,1)
        AdbOnline = [bool]$level
        Process = if($process -match '^\d+$'){$process}else{''}
        Connected = Read-PanelField $service '\bconnected=(true|false)'
        Visible = Read-PanelField $service 'panelVisible=(true|false)'
        Mode = Read-PanelField $service '\bmode=(on|off)'
        PacketAgeMs = Read-PanelField $service 'lastPacketAgeMs=(-?\d+)'
        WakeLock = Read-PanelField $service 'poweredKeepaliveHeld=(true|false)'
        ExternalPower = [bool]($battery -match '(?m)^\s*(AC|USB|Wireless|Dock) powered:\s*true')
        Percent = $level
        MilliVolt = Read-PanelField $battery '(?m)^\s*voltage:\s*(\d+)'
        ChargeMicroAh = Read-PanelField $battery '(?m)^\s*Charge counter:\s*(-?\d+)'
        CurrentMicroAmp = Read-PanelField $service 'currentMicroAmp=(-?\d+)'
        TempC = if($temp){[int]$temp / 10.0}else{$null}
    } | Export-Csv -LiteralPath $target -Append -Encoding utf8
    if ($temp -and [int]$temp -ge 420) { Write-Warning 'Test stopped at configured temperature limit.'; break }
    if ($timer.Elapsed.TotalSeconds -ge 60*$Minutes -or (Test-Path -LiteralPath "$target.stop")) { break }
    $next = [Math]::Min(60*$Minutes, $next+$IntervalSeconds)
} while ($true)
$rows = @(Import-Csv -LiteralPath $target)
$online = @($rows | Where-Object Connected -eq 'true')
$visible = @($rows | Where-Object Visible -eq 'true')
$stats = $rows | Where-Object TempC | Measure-Object TempC -Minimum -Maximum
"Samples $($rows.Count), connected $($online.Count), visible $($visible.Count), temperature $($stats.Minimum)–$($stats.Maximum) C, elapsed $($rows[-1].Seconds)s."
'While external power is connected, current and charge-counter changes describe net battery flow, not device consumption.'
