<#
  Buduje HandDeck dla Windows jako samodzielny (self-contained) pojedynczy plik EXE.
  Wynik: dist\windows\HandDeck.exe
  Uzycie: powershell -File scripts\build-windows.ps1 [-Test]
#>
param([switch]$Test)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root 'dist\windows'

if ($Test) {
    dotnet test "$root\windows\HandDeck.Tests" --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw 'Unit tests failed' }
    dotnet test "$root\tests\HandDeck.IntegrationTests" --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw 'Integration tests failed' }
}

New-Item -ItemType Directory -Force $out | Out-Null
dotnet publish "$root\windows\src\HandDeck.App" -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none -o $out --nologo
if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }
Get-ChildItem $out -Filter 'HandDeck.exe' | Select-Object Name, @{n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } }
Write-Host "Done: $out\HandDeck.exe"
