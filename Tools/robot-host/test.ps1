# 執行 robot-host 的 JVM 測試（不開 Unity）
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot; $tools = Split-Path $here
& (Join-Path $here 'build.ps1') | Out-Null
$ref = Join-Path $tools 'sdk-ref'; $fake = Join-Path $tools 'fake-sdk\out\fake-sdk.jar'
if (-not (Test-Path $fake)) { & (Join-Path $tools 'fake-sdk\build.ps1') | Out-Null }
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
exit ([Math]::Max($scanExit, $bridgeExit))
