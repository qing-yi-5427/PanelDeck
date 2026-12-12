#requires -Version 7.0
# Read only PanelDeck frame times. Do not reset the device's counters or capture any screen content.
param(
    [Parameter(Mandatory)][string]$Serial,
    [Parameter(Mandatory)][string]$OutputFile,
    [ValidateRange(1,1440)][int]$Minutes = 5,
    [ValidateRange(5,60)][int]$IntervalSeconds = 30,
    [string]$Adb = 'adb.exe'
)
$ErrorActionPreference = 'Stop'
$target = [IO.Path]::GetFullPath($OutputFile, $PWD.ProviderPath)
if (Test-Path -LiteralPath $target) { throw "The output file already exists." }
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target)) | Out-Null
$timer = [Diagnostics.Stopwatch]::StartNew()
$last = 0L
$next = 0
$initial = $true
$pidFirst = $null
$firstCounters = $null
$patterns = [ordered]@{
    Rendered='^Total frames rendered: (\d+)'
    Janky='^Janky frames: (\d+)'
    SlowUi='^Number Slow UI thread: (\d+)'
    SlowDraw='^Number Slow issue draw commands: (\d+)'
    Missed='^Number Frame deadline missed: (\d+)'
}
do {
    $delay = $next - $timer.Elapsed.TotalSeconds
    if ($delay -gt 0) { Start-Sleep -Seconds $delay }
    $data = @(& $Adb -s $Serial shell dumpsys gfxinfo com.paneldeck.aida framestats)
    if ($LASTEXITCODE) { throw 'No ADB connection' }
    $processLine = $data | Where-Object { $_ -match 'Graphics info for pid \d+ \[com\.paneldeck\.aida\]' } | Select-Object -First 1
    if (!$processLine) { throw 'No PanelDeck process' }
    if (!$pidFirst) { $pidFirst = $processLine } elseif ($pidFirst -ne $processLine) { throw 'PanelDeck restarted during sample' }
    # Some ROMs repeat statistics per window. Use only the first counter group.
    $counters = @{}
    foreach ($key in $patterns.Keys) {
        $line = $data -match $patterns[$key] | Select-Object -First 1
        if ($line -match $patterns[$key]) { $counters[$key] = [long]$Matches[1] }
    }
    if ($initial) { $firstCounters = $counters }
    $header = $null
    $incoming = foreach ($line in $data) {
        if ($line -match '^Flags,') { $header = $line.TrimEnd(',').Split(','); continue }
        if (!$header -or $line -notmatch '^\d+,') { continue }
        $values = $line.TrimEnd(',').Split(',')
        if($values.Length -ne $header.Length) { continue }
        $frame = @{}
        for ($i=0; $i -lt $header.Length; $i++) { $frame[$header[$i]] = $values[$i] }
        $vsync = [long]$frame.IntendedVsync
        $end = [long]$frame.FrameCompleted
        if($vsync -le $last -or $end -le $vsync -or $end-$vsync -gt 60000000000 -or !$frame.FrameDeadline) { continue }
        [pscustomobject]@{
            VSync = $vsync
            Flags = $frame.Flags
            IntervalMs = if ([long]$frame.FrameInterval -gt 0) { [Math]::Round([long]$frame.FrameInterval/1e6,3) }
            UiMs = [Math]::Round(([long]$frame.SyncQueued - [long]$frame.HandleInputStart)/1e6,3)
            SubmitMs = [Math]::Round(([long]$frame.SwapBuffers - [long]$frame.IssueDrawCommandsStart)/1e6,3)
            AfterSwapMs = [Math]::Round(($end - [long]$frame.SwapBuffers)/1e6,3)
            TotalMs = [Math]::Round(($end-$vsync)/1e6,3)
            BudgetMs = [Math]::Round(([long]$frame.FrameDeadline-$vsync)/1e6,3)
            Late = $end -gt [long]$frame.FrameDeadline
        }
    }
    $batch = @($incoming | Sort-Object VSync -Unique)
    if ($batch.Count) {
        $last = $batch[-1].VSync
        if (!$initial) { $batch | Export-Csv -LiteralPath $target -Encoding utf8 -Append }
    }
    $initial = $false
    if ($timer.Elapsed.TotalSeconds -ge 60*$Minutes -or (Test-Path -LiteralPath "$target.stop")) { break }
    $next = [Math]::Min(60*$Minutes, $next+$IntervalSeconds)
} while ($true)
if (!(Test-Path -LiteralPath $target)) { throw 'No timestamped frames collected' }
$frames = @(Import-Csv -LiteralPath $target)
"Observed $($frames.Count) distinct frame timestamps, $(($frames | Where-Object Late -eq 'True' | Measure-Object).Count) past the reported deadline, elapsed $([int]$timer.Elapsed.TotalSeconds)s."
foreach ($key in $patterns.Keys) {
    if ($counters.ContainsKey($key) -and $firstCounters.ContainsKey($key) -and $counters[$key] -ge $firstCounters[$key]) {
        "Android process counter change $key=$($counters[$key]-$firstCounters[$key])"
    }
}
foreach ($field in 'UiMs','SubmitMs','AfterSwapMs','TotalMs','BudgetMs','IntervalMs') {
    $values = @($frames | Where-Object { $_.$field -ne '' } | ForEach-Object { [double]$_.$field } | Sort-Object)
    if (!$values.Count) { continue }
    "$field p50=$($values[[Math]::Ceiling($values.Count*.50)-1]) p95=$($values[[Math]::Ceiling($values.Count*.95)-1])"
}
