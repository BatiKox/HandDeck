<#
  Buduje HandDeck dla Windows jako samodzielny (self-contained) pojedynczy plik EXE – użytkownik końcowy nie potrzebuje
  .NET SDK ani runtime. Wynik: dist\windows\HandDeck.exe (wersja portable).
  Użycie: powershell -File scripts\build-windows.ps1 [-Test]
#>
param([switch]$Test)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root 'dist\windows'

if ($Test) {
    dotnet test "$root\windows\HandDeck.Tests" --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw 'Testy jednostkowe nie powiodły się' }
    dotnet test "$root\tests\HandDeck.IntegrationTests" --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw 'Testy integracyjne nie powiodły się' }
}

if (Test-Path $out) { Remove-Item $out -Recurse -Force }
dotnet publish "$root\windows\src\HandDeck.App" -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none -o $out --nologo
if ($LASTEXITCODE -ne 0) { throw 'Publikacja nie powiodła się' }
Get-ChildItem $out | Select-Object Name, @{n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } }
Write-Host "Gotowe: $out\HandDeck.exe"
