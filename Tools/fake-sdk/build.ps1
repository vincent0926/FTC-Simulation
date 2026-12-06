# 建置假 FTC SDK：1) 複製真 SDK 的乾淨閉包 2) 編譯手寫來源 3) 打包 out/fake-sdk.jar
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$tools = Split-Path $here
$ref = Join-Path $tools 'sdk-ref'
if (-not (Test-Path (Join-Path $ref 'RobotCore.jar'))) { & (Join-Path $tools 'extract-sdk.ps1') | Out-Null }
$out = Join-Path $here 'out'
$classes = Join-Path $out 'classes'
Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $classes | Out-Null

& java (Join-Path $tools 'robot-host\tools\CopyClean.java') (Join-Path $here 'clean-roots.txt') (Join-Path $here 'src') $classes `
    (Join-Path $ref 'RobotCore.jar') (Join-Path $ref 'Hardware.jar') (Join-Path $ref 'FtcCommon.jar')
if ($LASTEXITCODE -ne 0) { throw 'CopyClean 失敗' }

$srcs = @(Get-ChildItem (Join-Path $here 'src') -Recurse -Filter *.java | ForEach-Object { $_.FullName })
# 與 robot-host 共用的型別（執行時由 host 的 ClassLoader 提供唯一一份；這裡編進去只為了編譯與符號掃描）
$shared = Join-Path (Join-Path $tools 'robot-host') 'src/com/ftcsim/host'
$srcs += @('SimClock','Session','SessionEvents','Protocol','AuxHardware' | ForEach-Object { Join-Path $shared "$_.java" })
& javac --release 24 -encoding UTF-8 -proc:none -nowarn -d $classes -cp $classes @srcs
if ($LASTEXITCODE -ne 0) { throw 'javac 失敗' }

& jar cf (Join-Path $out 'fake-sdk.jar') -C $classes .
if ($LASTEXITCODE -ne 0) { throw 'jar 失敗' }
"OK: $(Join-Path $out 'fake-sdk.jar')"
