# 從 Gradle 快取解出 FTC SDK / FTCLib / Pedro 的 classes.jar 到 Tools/sdk-ref/（僅供編譯與 javap 參考，不進版控）
$ErrorActionPreference = 'Stop'
$cache = Join-Path $env:USERPROFILE '.gradle\caches\modules-2\files-2.1'
$out = Join-Path $PSScriptRoot 'sdk-ref'
New-Item -ItemType Directory -Force $out | Out-Null
$wanted = @(
  'org.firstinspires.ftc\RobotCore','org.firstinspires.ftc\Hardware','org.firstinspires.ftc\FtcCommon',
  'org.firstinspires.ftc\Vision','org.ftclib.ftclib\core',
  'com.pedropathing\core','com.pedropathing\revhub','com.pedropathing\tuning')
foreach ($w in $wanted) {
  $f = Get-ChildItem (Join-Path $cache $w) -Recurse -Include *.aar,*.jar |
       Where-Object { $_.Name -notmatch 'sources|javadoc' } | Select-Object -First 1
  if (-not $f) { throw "找不到 $w" }
  $parts = $w.Split('\')
  $name = if ($parts[0] -eq 'org.ftclib.ftclib') { "ftclib-$($parts[1])" }
          elseif ($parts[0] -eq 'com.pedropathing') { "pedro-$($parts[1])" }
          else { $parts[1] }
  $dest = Join-Path $out "$name.jar"
  if ($f.Extension -eq '.jar') { Copy-Item $f.FullName $dest -Force }
  else {
    $tmp = Join-Path $env:TEMP "aar-$name"
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory($f.FullName, $tmp)
    Copy-Item (Join-Path $tmp 'classes.jar') $dest -Force
  }
  "{0,-12} <- {1}" -f $name, $f.Name
}
