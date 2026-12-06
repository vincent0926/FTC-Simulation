# 開發用：只重建（可略過）並跑指定情境。  powershell -File Tools\quick-scenarios.ps1 robottest launchtest [-NoBuild]
param([switch]$NoBuild, [Parameter(ValueFromRemainingArguments = $true)][string[]]$Names)
$Root = (Resolve-Path "$PSScriptRoot\..").Path
$Unity = "C:/Program Files/Unity/Hub/Editor/6000.6.5f1/Editor/Unity.exe"
$Out = Join-Path $Root "TestResults"; New-Item -ItemType Directory -Force $Out | Out-Null
if (-not $NoBuild) {
    & powershell -ExecutionPolicy Bypass -File "$Root\Tools\robot-host\build.ps1" | Out-Null
    & powershell -ExecutionPolicy Bypass -File "$Root\Tools\fake-sdk\build.ps1" | Out-Null
    $p = Start-Process $Unity -ArgumentList @("-batchmode","-nographics","-quit","-projectPath","`"$Root`"","-executeMethod","BuildTool.BuildWindows","-logFile","`"$Out\build.log`"") -Wait -PassThru -NoNewWindow
    if ($p.ExitCode -ne 0) { Write-Host "BUILD FAILED"; exit 1 }
}
$Exe = Join-Path $Root "Build\FTC-Sim\FTC-Sim.exe"
foreach ($n in $Names) {
    $p = Start-Process $Exe -ArgumentList @("-batchmode","-nographics","-$n","-logFile","`"$Out\$n.log`"") -Wait -PassThru -NoNewWindow
    Write-Host ("{0}: exit {1}" -f $n, $p.ExitCode)
    Get-Content (Join-Path $Root "Build\FTC-Sim\TestResults\$n.json") -Raw | Write-Host
}
