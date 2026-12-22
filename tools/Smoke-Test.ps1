<#
Headless smoke test: builds the game (optional), runs a dedicated server and a
few bot clients on this PC for a few minutes, stops them, and summarizes the
logs with Summarize-Log.ps1. Catches problems that only show up in a real
build (Play Mode hides some of them).

Unity must be closed when building (it locks the project).

  powershell -ExecutionPolicy Bypass -File tools\Smoke-Test.ps1 -Build
  powershell -ExecutionPolicy Bypass -File tools\Smoke-Test.ps1 -Mode conquest -Bots 5 -Seconds 300
  powershell -ExecutionPolicy Bypass -File tools\Smoke-Test.ps1 -Build -UnityExe "D:\Unity\6000.4.6f1\Editor\Unity.exe"
  powershell -ExecutionPolicy Bypass -File tools\Smoke-Test.ps1 -Build -Lag 150 -Loss 2 -Bots 6

-Lag (ms) and -Loss (percent) give every bot a bad connection through
Fish-Net's latency simulator, which only exists in Development builds: with
either set, -Build makes a Development build. The test fails if the server
kicks a bot for movement (bots are honest players, so any kick is a false one).

Output goes to Builds\SmokeTest (ignored by git). Windows may ask to allow the
game through the firewall; the test only uses this PC, so Cancel is fine.
#>
param(
    [switch]$Build,
    [string]$UnityExe = "",
    [ValidateSet("attack", "conquest", "front")][string]$Mode = "attack",
    [int]$Bots = 3,
    [int]$Seconds = 240,
    [int]$Port = 7790,
    [ValidateRange(0, 2000)][int]$Lag = 0,
    [ValidateRange(0, 50)][double]$Loss = 0
)

$badConnection = $Lag -gt 0 -or $Loss -gt 0

# Each game process (server or bot) commits about 300 MB. Running out of
# commit (RAM + page file) makes Windows fail allocations in every program,
# so refuse a run that would leave less than 3 GB spare.
$os = Get-CimInstance Win32_OperatingSystem
$commitFreeMB = [int]($os.FreeVirtualMemory / 1KB)
$neededMB = ($Bots + 1) * 350 + 3072
if ($commitFreeMB -lt $neededMB) {
    $fits = [math]::Max(0, [math]::Floor(($commitFreeMB - 3072) / 350) - 1)
    Write-Output ("Not enough memory for {0} bots: about {1} MB needed, {2} MB of commit left. Close programs or use -Bots {3}." -f $Bots, $neededMB, $commitFreeMB, $fits)
    exit 1
}

$projectRoot = Split-Path -Parent $PSScriptRoot
$buildFolder = Join-Path $projectRoot "Builds\SmokeTest"

if ($Build) {
    if ($UnityExe -eq "") {
        $versionLine = Get-Content (Join-Path $projectRoot "ProjectSettings\ProjectVersion.txt") | Where-Object { $_ -like "m_EditorVersion:*" } | Select-Object -First 1
        $version = ($versionLine -split ":\s*")[1].Trim()
        $UnityExe = "C:\Program Files\Unity\Hub\Editor\$version\Editor\Unity.exe"

        # Unity Hub's custom install folder, if one is set.
        $hubSetting = Join-Path $env:APPDATA "UnityHub\secondaryInstallPath.json"
        if (-not (Test-Path -LiteralPath $UnityExe) -and (Test-Path -LiteralPath $hubSetting)) {
            $hubFolder = (Get-Content -Raw -LiteralPath $hubSetting | ConvertFrom-Json)
            if ($hubFolder) { $UnityExe = Join-Path $hubFolder "$version\Editor\Unity.exe" }
        }
    }

    if (-not (Test-Path -LiteralPath $UnityExe)) {
        Write-Output "Unity not found at $UnityExe. Pass -UnityExe with the path to Unity.exe."
        exit 1
    }

    if (Test-Path -LiteralPath (Join-Path $projectRoot "Temp\UnityLockfile")) {
        Write-Output "The project looks open in Unity (Temp\UnityLockfile). Close Unity first."
        exit 1
    }

    $buildLog = Join-Path $projectRoot "Builds\smoke-build.log"
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $buildLog) | Out-Null
    $buildArgs = @(
        "-batchmode", "-quit", "-projectPath", "`"$projectRoot`"",
        "-executeMethod", "PlaytestBuild.BuildFromCommandLine", "-buildOutput", "`"$buildFolder`"",
        "-logFile", "`"$buildLog`"")
    if ($badConnection) { $buildArgs += "-development" }

    Write-Output ("Building{0} into $buildFolder (log: $buildLog)..." -f $(if ($badConnection) { " a Development build" } else { "" }))

    $unity = Start-Process -FilePath $UnityExe -Wait -PassThru -WindowStyle Hidden -ArgumentList $buildArgs

    if ($unity.ExitCode -ne 0) {
        Write-Output "Build failed (exit code $($unity.ExitCode)). See $buildLog."
        exit 1
    }
}

$exe = Get-ChildItem -LiteralPath $buildFolder -Filter *.exe -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -notlike "UnityCrashHandler*" } | Select-Object -First 1

if ($null -eq $exe) {
    Write-Output "No build in $buildFolder. Run with -Build first."
    exit 1
}

$logDir = Join-Path $buildFolder "smoke-logs"
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
Get-ChildItem -LiteralPath $logDir -Filter *.log | Remove-Item -Force

$procs = @()

try {
    $serverLog = Join-Path $logDir "server.log"
    $procs += Start-Process -FilePath $exe.FullName -PassThru -WindowStyle Hidden -ArgumentList @(
        "-batchmode", "-nographics", "-server", "-mode", $Mode, "-port", "$Port", "-minplayers", "2",
        "-logFile", "`"$serverLog`"")
    Write-Output "Server started ($Mode, UDP $Port)."
    Start-Sleep -Seconds 12

    for ($i = 1; $i -le $Bots; $i++) {
        $botLog = Join-Path $logDir ("bot{0}.log" -f $i)
        $botArgs = @(
            "-batchmode", "-nographics", "-bot", "-connect", "127.0.0.1:$Port", "-name", "Bot$i",
            "-logFile", "`"$botLog`"")
        if ($badConnection) { $botArgs += @("-lag", "$Lag", "-loss", $Loss.ToString([Globalization.CultureInfo]::InvariantCulture)) }
        $procs += Start-Process -FilePath $exe.FullName -PassThru -WindowStyle Hidden -ArgumentList $botArgs
        Start-Sleep -Seconds 2
    }

    Write-Output ("$Bots bot(s) joined{0}. Running for $Seconds s..." -f $(if ($badConnection) { " with +$Lag ms and $Loss% loss" } else { "" }))
    Start-Sleep -Seconds $Seconds
}
finally {
    foreach ($p in $procs) {
        try { if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction Stop } } catch {}
    }

    # A forced stop skips the game's own cleanup: remove the pid files the
    # server and bots wrote, so StopServer.bat / StopBots.bat find nothing stale.
    Get-ChildItem -LiteralPath $buildFolder -Filter *.pid -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
}

$summarize = Join-Path $PSScriptRoot "Summarize-Log.ps1"
& $summarize (Join-Path $logDir "server.log")

$botErrors = 0
Get-ChildItem -LiteralPath $logDir -Filter "bot*.log" | ForEach-Object {
    $count = @(Select-String -LiteralPath $_.FullName -Pattern "Exception").Count
    $botErrors += $count
    Write-Output ("{0}: {1} exception line(s)" -f $_.Name, $count)
}

$serverLogPath = Join-Path $logDir "server.log"
$serverErrors = @(Select-String -LiteralPath $serverLogPath -Pattern "Exception").Count
$roundLive = @(Select-String -LiteralPath $serverLogPath -Pattern "^Round \d+ is live").Count
$movementKicks = @(Select-String -LiteralPath $serverLogPath -Pattern "^\[Movement Server\] Kicked").Count
$corrections = @(Select-String -LiteralPath $serverLogPath -Pattern "^\[Movement Server\] Corrected").Count

if ($badConnection) {
    $simulated = @(Get-ChildItem -LiteralPath $logDir -Filter "bot*.log" | Select-String -Pattern "Simulating a bad connection").Count
    Write-Output ("Bad connection active on {0} of {1} bot(s); {2} movement correction(s), {3} movement kick(s)." -f $simulated, $Bots, $corrections, $movementKicks)
    if ($simulated -lt $Bots) { Write-Output "WARNING: lag simulation needs a Development build (run with -Build)." }
}

Write-Output ""
if ($serverErrors -eq 0 -and $botErrors -eq 0 -and $roundLive -gt 0 -and $movementKicks -eq 0) {
    Write-Output "SMOKE TEST PASSED: a round went live, no exceptions and no movement kicks."
    exit 0
}

Write-Output ("SMOKE TEST FAILED: {0} server and {1} bot exception line(s), {2} live round(s), {3} movement kick(s). Logs: {4}" -f $serverErrors, $botErrors, $roundLive, $movementKicks, $logDir)
exit 1
