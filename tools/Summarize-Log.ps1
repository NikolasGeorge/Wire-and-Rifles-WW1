<#
Summarizes a Wire and Warfare log (Player.log, server.log, botN.log or the
Unity Editor.log) for playtest triage: exceptions, F8 bug markers, rounds,
joins and kicks, rejected shots and movement corrections, and server stats.

Usage:
  powershell -ExecutionPolicy Bypass -File tools\Summarize-Log.ps1 <log file> [-Top 10]
or drag a log file onto tools\SummarizeLog.bat.
#>
param(
    [Parameter(Mandatory = $true, Position = 0)][string]$Path,
    [int]$Top = 10
)

if (-not (Test-Path -LiteralPath $Path)) {
    Write-Output "No such file: $Path"
    exit 1
}

$lines = @(Get-Content -LiteralPath $Path -Encoding UTF8)

function Write-Section([string]$title) {
    Write-Output ""
    Write-Output ("== " + $title + " " + ("=" * [Math]::Max(3, 60 - $title.Length)))
}

# Numbers vary per line; replace them so the same problem groups together.
function Get-Shape([string]$text) {
    return ([regex]::Replace($text, '-?\d+(\.\d+)?', '#')).Trim()
}

function Write-Counts($table, [int]$limit) {
    if ($table.Count -eq 0) {
        Write-Output "  (none)"
        return
    }

    $table.GetEnumerator() | Sort-Object -Property Value -Descending | Select-Object -First $limit | ForEach-Object {
        Write-Output ("  {0,5}  {1}" -f $_.Value, $_.Key)
    }

    if ($table.Count -gt $limit) {
        Write-Output ("  ... and {0} more kinds" -f ($table.Count - $limit))
    }
}

$exceptions = @{}
$shotRejects = @{}
$corrections = @{}
$looseHits = 0
$markers = New-Object System.Collections.Generic.List[string]
$rounds = New-Object System.Collections.Generic.List[string]
$connections = New-Object System.Collections.Generic.List[string]
$stats = New-Object System.Collections.Generic.List[object]

$inMarker = $false
$marker = $null

foreach ($line in $lines) {
    if ($inMarker) {
        $marker += "`n" + $line
        if ($line -match '^={20,}$') {
            $markers.Add($marker)
            $inMarker = $false
        }
        continue
    }

    if ($line -match '^=+ BUG MARKER #\d+ =+$') {
        $inMarker = $true
        $marker = $line
        continue
    }

    if ($line -match '^([A-Za-z_][\w\.]*(Exception|Error))(: .*)?$' -and $line -notmatch '^\(Filename') {
        $key = $line
        if ($key.Length -gt 160) { $key = $key.Substring(0, 160) + "..." }
        $exceptions[$key] = 1 + [int]$exceptions[$key]
        continue
    }

    if ($line -match '^\[Rifle Server\] Hit accepted on the 2\.5 m rule only') {
        $looseHits++
        continue
    }

    if ($line -match '^\[Rifle Server\] (.+)$') {
        $key = Get-Shape $Matches[1]
        $shotRejects[$key] = 1 + [int]$shotRejects[$key]
        continue
    }

    if ($line -match '^\[Movement Server\] Corrected (.+?): ') {
        $corrections[$Matches[1]] = 1 + [int]$corrections[$Matches[1]]
        continue
    }

    if ($line -match '^\[Movement Server\] Kicked' -or $line -match '^Kicked ' -or $line -match '^Refused ' `
        -or $line -match '^\[Server\] Client \d+ ' -or $line -match '^\[Bot\] Refused') {
        $connections.Add($line)
        continue
    }

    if ($line -match '^Round \d+ (is live|over:)' -or $line -match '^\[Attack and Secure\]' -or $line -match '^Game mode: ') {
        $rounds.Add($line)
        continue
    }

    $m = [regex]::Match($line, '^\[Stats\] (\d+) players? \| frame avg ([\d\.]+) ms, p95 ([\d\.]+), max ([\d\.]+), (\d+) over [\d\.]+ ms \| ([\d\.]+) ticks/s \(target (\d+)\) \| (\d+) MB(?: \| out ([\d\.]+) KB/s(?: \([\d\.]+ per player\))?, in ([\d\.]+) KB/s)?')
    if ($m.Success) {
        $stats.Add([pscustomobject]@{
            Players = [int]$m.Groups[1].Value
            Avg = [double]$m.Groups[2].Value
            P95 = [double]$m.Groups[3].Value
            Max = [double]$m.Groups[4].Value
            Slow = [int]$m.Groups[5].Value
            Ticks = [double]$m.Groups[6].Value
            Target = [int]$m.Groups[7].Value
            MB = [int]$m.Groups[8].Value
            OutKB = if ($m.Groups[9].Success) { [double]$m.Groups[9].Value } else { $null }
            InKB = if ($m.Groups[10].Success) { [double]$m.Groups[10].Value } else { $null }
        })
    }
}

Write-Output ("Log: " + (Resolve-Path -LiteralPath $Path) + " (" + $lines.Count + " lines)")

Write-Section "F8 bug markers ($($markers.Count))"
if ($markers.Count -eq 0) { Write-Output "  (none)" } else { $markers | ForEach-Object { Write-Output $_; Write-Output "" } }

Write-Section "Exceptions and errors (by message)"
Write-Counts $exceptions $Top

Write-Section "Rounds"
if ($rounds.Count -eq 0) { Write-Output "  (none)" }
else {
    if ($rounds.Count -gt 30) { Write-Output ("  ... {0} earlier lines" -f ($rounds.Count - 30)) }
    $rounds | Select-Object -Last 30 | ForEach-Object { Write-Output ("  " + $_) }
}

Write-Section "Joins, refusals and kicks"
if ($connections.Count -eq 0) { Write-Output "  (none)" }
else {
    if ($connections.Count -gt 30) { Write-Output ("  ... {0} earlier lines" -f ($connections.Count - 30)) }
    $connections | Select-Object -Last 30 | ForEach-Object { Write-Output ("  " + $_) }
}

Write-Section "Server shot checks (rejections)"
Write-Counts $shotRejects $Top
Write-Output ("  Hits accepted on the 2.5 m rule only: {0}" -f $looseHits)

Write-Section "Movement corrections (by player)"
Write-Counts $corrections $Top

Write-Section "Server stats ($($stats.Count) samples)"
if ($stats.Count -eq 0) { Write-Output "  (none: only a dedicated server, or a host started with -stats, logs these)" }
else {
    $target = $stats[$stats.Count - 1].Target
    $slowTicks = @($stats | Where-Object { $_.Ticks -lt $_.Target * 0.95 }).Count
    Write-Output ("  Most players:      {0}" -f ($stats | Measure-Object -Property Players -Maximum).Maximum)
    Write-Output ("  Frame avg (mean):  {0:0.0} ms" -f ($stats | Measure-Object -Property Avg -Average).Average)
    Write-Output ("  Worst p95 frame:   {0:0.0} ms" -f ($stats | Measure-Object -Property P95 -Maximum).Maximum)
    Write-Output ("  Worst frame:       {0:0.0} ms" -f ($stats | Measure-Object -Property Max -Maximum).Maximum)
    Write-Output ("  Lowest ticks/s:    {0:0.0} (target {1}); {2} sample(s) under 95%" -f ($stats | Measure-Object -Property Ticks -Minimum).Minimum, $target, $slowTicks)
    Write-Output ("  Memory first/last: {0} MB / {1} MB" -f $stats[0].MB, $stats[$stats.Count - 1].MB)
    $traffic = @($stats | Where-Object { $null -ne $_.OutKB })
    if ($traffic.Count -gt 0) {
        $busiest = $traffic | Sort-Object -Property OutKB -Descending | Select-Object -First 1
        $perPlayer = if ($busiest.Players -gt 0) { $busiest.OutKB / $busiest.Players } else { 0 }
        Write-Output ("  Peak upload:       {0:0.0} KB/s with {1} players ({2:0.0} per player); peak download {3:0.0} KB/s" -f $busiest.OutKB, $busiest.Players, $perPlayer, ($traffic | Measure-Object -Property InKB -Maximum).Maximum)
    }
}
