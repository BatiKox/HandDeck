<#
  Buduje instalator HandDeck: publikuje samodzielny EXE do artifacts\publish i kompiluje installer\HandDeck.iss (Inno Setup 6).
  Wynik: dist\windows\HandDeck-Setup-<wersja>.exe.   Użycie: powershell -File scripts\build-installer.ps1
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$pub = Join-Path $root 'artifacts\publish'
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Brak Inno Setup 6 (winget install JRSoftware.InnoSetup).' }

if (Test-Path $pub) { Remove-Item $pub -Recurse -Force }
dotnet publish "$root\windows\src\HandDeck.App" -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none -o $pub --nologo
if ($LASTEXITCODE -ne 0) { throw 'Publikacja nie powiodła się' }
New-Item -ItemType Directory -Force (Join-Path $root 'dist\windows') | Out-Null
& $iscc "$root\installer\HandDeck.iss"
if ($LASTEXITCODE -ne 0) { throw 'Kompilacja instalatora nie powiodła się' }
Get-ChildItem "$root\dist\windows\HandDeck-Setup-*.exe" | Select-Object Name, @{n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } }