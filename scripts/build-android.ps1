<#
  Buduje APK HandDeck dla Androida (bez Android Studio – wymaga Android SDK i JDK 17+).
  - domyślnie: APK debug (podpisany kluczem debug, do instalacji bocznej),
  - -Release: APK release; jest podpisany tylko, jeśli istnieje android\keystore.properties (patrz docs\BUILD.md).
  Wynik: dist\android\*.apk
  Użycie: powershell -File scripts\build-android.ps1 [-Release] [-Test]
#>
param([switch]$Release, [switch]$Test)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if (-not $env:ANDROID_HOME) { $env:ANDROID_HOME = 'E:\Android\sdk' }
$out = Join-Path $root 'dist\android'
New-Item -ItemType Directory -Force $out | Out-Null

Push-Location "$root\android"
try {
    $tasks = @()
    if ($Test) { $tasks += 'testDebugUnitTest' }
    $tasks += if ($Release) { 'assembleRelease' } else { 'assembleDebug' }
    & .\gradlew.bat @tasks --console=plain
    if ($LASTEXITCODE -ne 0) { throw 'Budowanie Androida nie powiodło się' }
} finally { Pop-Location }

$apk = if ($Release) { Get-ChildItem "$root\android\app\build\outputs\apk\release\*.apk" | Select-Object -First 1 }
       else { Get-Item "$root\android\app\build\outputs\apk\debug\app-debug.apk" }
$dest = Join-Path $out ("HandDeck-" + ($(if ($Release) { 'release' } else { 'debug' })) + ".apk")
Copy-Item $apk.FullName $dest -Force
if ($Release -and $apk.Name -like '*unsigned*') {
    Write-Warning 'APK release jest niepodpisany – utwórz android\keystore.properties (docs\BUILD.md), aby go podpisać.'
}
Write-Host "Gotowe: $dest"
