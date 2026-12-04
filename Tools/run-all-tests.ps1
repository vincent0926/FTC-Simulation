# Runs EditMode tests, builds the player, then every scenario test in the built exe.
# Exit code 0 only if everything passes.
#   powershell -ExecutionPolicy Bypass -File Tools\run-all-tests.ps1 [-SkipBuild] [-SoakSeconds 300]
param(
    [switch]$SkipBuild,
    [int]$SoakSeconds = 300,
    [string]$Unity = "C:/Program Files/Unity/Hub/Editor/6000.6.5f1/Editor/Unity.exe"
)

$Root = (Resolve-Path "$PSScriptRoot\..").Path
$Out = Join-Path $Root "TestResults"
New-Item -ItemType Directory -Force $Out | Out-Null
$Exe = Join-Path $Root "Build\FTC-Sim\FTC-Sim.exe"
$results = @()

function Invoke-Step([string]$name, [string]$file, [string[]]$argv) {
    Write-Host "== $name"
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $p = Start-Process -FilePath $file -ArgumentList $argv -Wait -PassThru -NoNewWindow
    $sw.Stop()
    $ok = ($p.ExitCode -eq 0)
    $state = if ($ok) { "PASS" } else { "FAIL" }
    Write-Host ("   {0} (exit {1}, {2:N0} s)" -f $state, $p.ExitCode, $sw.Elapsed.TotalSeconds)
    $script:results += [pscustomobject]@{ Step = $name; Result = $state; Exit = $p.ExitCode }
    return $ok
}

# 1. EditMode
$ok = Invoke-Step "editmode" $Unity @("-batchmode", "-nographics", "-projectPath", "`"$Root`"",
    "-runTests", "-testPlatform", "EditMode",
    "-testResults", "`"$Out\editmode.xml`"", "-logFile", "`"$Out\editmode.log`"")
if ($ok -and (Test-Path "$Out\editmode.xml")) {
    [xml]$x = Get-Content "$Out\editmode.xml"
    $r = $x.'test-run'
    Write-Host "   tests: total=$($r.total) passed=$($r.passed) failed=$($r.failed)"
}

# 2. Build (scenarios run in the player)
if (-not $SkipBuild) {
    $built = Invoke-Step "build" $Unity @("-batchmode", "-nographics", "-quit", "-projectPath", "`"$Root`"",
        "-executeMethod", "BuildTool.BuildWindows", "-logFile", "`"$Out\build.log`"")
} else { $built = Test-Path $Exe }

# 3. Scenarios
$scenarios = @(
    @{ n = "fieldtest"; a = @() },
    @{ n = "balltest";  a = @() },
    @{ n = "hivetest";  a = @() },
    @{ n = "drivetest"; a = @() },
    @{ n = "opmodetest"; a = @() },
    @{ n = "opmodeneg-compile"; a = @() },
    @{ n = "opmodeneg-throw"; a = @() },
    @{ n = "opmodeneg-stuck"; a = @() },
    @{ n = "opmodesoak"; a = @("$SoakSeconds") },
    @{ n = "soaktest";  a = @("$SoakSeconds") }
)
foreach ($s in $scenarios) {
    if (-not $built) {
        $results += [pscustomobject]@{ Step = $s.n; Result = "SKIP (no build)"; Exit = "-" }
        continue
    }
    $argv = @("-batchmode", "-nographics", "-$($s.n)") + $s.a + @("-logFile", "`"$Out\$($s.n).log`"")
    Invoke-Step $s.n $Exe $argv | Out-Null
}

Write-Host ""
$results | Format-Table -AutoSize | Out-String | Write-Host
Write-Host "Scenario JSON results: $(Join-Path $Root 'Build\FTC-Sim\TestResults')"
$failed = @($results | Where-Object { $_.Result -ne "PASS" }).Count
if ($failed -gt 0) { Write-Host "FAILED: $failed step(s)"; exit 1 }
Write-Host "ALL PASSED"
exit 0
