# 執行 robot-host 的 JVM 測試（不開 Unity）
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot; $tools = Split-Path $here
& (Join-Path $here 'build.ps1') | Out-Null
$ref = Join-Path $tools 'sdk-ref'; $fake = Join-Path $tools 'fake-sdk\out\fake-sdk.jar'
# 假 SDK 內含 robot-host 的共用型別（SimClock、Session、Protocol…），每次都重建，避免拿到過期的 jar
& (Join-Path $tools 'fake-sdk\build.ps1') | Out-Null
$t = Join-Path $here 'out\test'; $fx = Join-Path $t 'fixtures'; $good = Join-Path $t 'good'
New-Item -ItemType Directory -Force $fx, $good | Out-Null
$realCp = (Get-ChildItem $ref -Filter *.jar | % { $_.FullName }) -join ';'
& javac -encoding UTF-8 -d $fx -cp $realCp (Get-ChildItem (Join-Path $here 'test\fixtures') -Filter *.java | % { $_.FullName })
if ($LASTEXITCODE -ne 0) { throw '夾具編譯失敗' }
$ftclib = Join-Path $ref 'ftclib-core.jar'
& javac -encoding UTF-8 -d $good -cp "$fake;$ftclib" (Get-ChildItem (Join-Path $tools 'sample-teamcode\good') -Filter *.java | % { $_.FullName })
if ($LASTEXITCODE -ne 0) { throw '範例編譯失敗（只用假 SDK + FTCLib）' }
$cls = Join-Path $here 'out\classes'
& javac -encoding UTF-8 -d $t -cp $cls (Join-Path $here 'test\ScannerTest.java')
if ($LASTEXITCODE -ne 0) { throw '測試編譯失敗' }
$ejml = Get-ChildItem (Join-Path $env:USERPROFILE '.gradle\caches\modules-2\files-2.1\org.ejml') -Recurse -Filter '*.jar' | ? { $_.Name -notmatch 'sources|javadoc' } | % { $_.FullName }
& java -cp "$t;$cls" ScannerTest $fake $ftclib $fx $good (Join-Path $ref 'pedro-core.jar') (Join-Path $ref 'pedro-revhub.jar') (Join-Path $ref 'pedro-tuning.jar') @ejml
$scanExit = $LASTEXITCODE
& javac -encoding UTF-8 -d $t -cp $cls (Join-Path $here 'test\BridgeTest.java')
if ($LASTEXITCODE -ne 0) { throw 'BridgeTest compile failed' }
$golden = Join-Path $tools '..\docs\spec\protocol-golden.hex'
& java -cp "$t;$cls" BridgeTest $golden $cls
$bridgeExit = $LASTEXITCODE
& javac -encoding UTF-8 -d $t -cp $cls (Join-Path $here 'test\CompilerTest.java')
if ($LASTEXITCODE -ne 0) { throw 'CompilerTest compile failed' }
$work = Join-Path $here 'out\work'
# 團隊函式庫夾具：用真 SDK 編譯（內含假 SDK 沒有的 LED），打包成 jar 當作 --lib
$teamlibCls = Join-Path $t 'teamlib-classes'; New-Item -ItemType Directory -Force $teamlibCls | Out-Null
& javac -encoding UTF-8 -d $teamlibCls -cp $realCp (Join-Path $here 'test\fixtures-lib\teamlib\LedHelper.java')
if ($LASTEXITCODE -ne 0) { throw 'teamlib compile failed' }
$teamlib = Join-Path $t 'teamlib.jar'
& jar cf $teamlib -C $teamlibCls .
$libs = @($fake, $ftclib) + @($ejml) + @($teamlib) + @((Join-Path $ref 'pedro-core.jar'), (Join-Path $ref 'pedro-revhub.jar'), (Join-Path $ref 'pedro-tuning.jar'))
$mixed = Join-Path $here 'test\teamcode-mixed'
& java "-DmixedDir=$mixed" -cp "$t;$cls" CompilerTest $cls (Join-Path $tools 'sample-teamcode') $work @libs
$compilerExit = $LASTEXITCODE
& javac -encoding UTF-8 -d $t -cp $cls (Join-Path $here 'test\OpModeRunnerTest.java')
if ($LASTEXITCODE -ne 0) { throw 'OpModeRunnerTest compile failed' }
$sample = Join-Path $tools 'sample-teamcode'
& java -cp "$t;$cls" OpModeRunnerTest $fake $ftclib (Join-Path $here 'out\runner-work') (Join-Path $here 'test\opmodes') (Join-Path $sample 'good') (Join-Path $sample 'busy') (Join-Path $sample 'throws')
$runnerExit = $LASTEXITCODE
exit ([Math]::Max([Math]::Max([Math]::Max($scanExit, $bridgeExit), $compilerExit), $runnerExit))
