# 編譯 robot-host（src）→ out/classes；測試夾具用真 SDK jar 編譯（因為它們故意引用假 SDK 沒有的類別）
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot; $tools = Split-Path $here
$out = Join-Path $here 'out'; $classes = Join-Path $out 'classes'
Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $classes | Out-Null
$srcs = @(Get-ChildItem (Join-Path $here 'src') -Recurse -Filter *.java | % { $_.FullName })
& javac --release 24 -encoding UTF-8 -d $classes @srcs
if ($LASTEXITCODE -ne 0) { throw 'javac 失敗' }
"OK: $classes"
