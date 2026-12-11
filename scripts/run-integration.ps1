<#
  Test międzyplatformowy: uruchamia prawdziwy serwer HandDeck (tests/HandDeck.TestServer, atrapy usług systemowych,
  tylko loopback) i wykonuje testy klienta Android (JVM) przeciwko niemu.
  Użycie: powershell -File scripts\run-integration.ps1
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$env:ANDROID_HOME = if ($env:ANDROID_HOME) { $env:ANDROID_HOME } else { 'E:\Android\sdk' }

Write-Host '== Budowanie serwera testowego =='
dotnet build "$root\tests\HandDeck.TestServer" -c Debug --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Budowanie TestServer nie powiodło się' }

$psi = New-Object System.Diagnostics.ProcessStartInfo
$psi.FileName = 'dotnet'
$psi.Arguments = "run --no-build --project `"$root\tests\HandDeck.TestServer`""
$psi.RedirectStandardInput = $true
$psi.RedirectStandardOutput = $true
$psi.UseShellExecute = $false
$psi.CreateNoWindow = $true
$server = [System.Diagnostics.Process]::Start($psi)
try {
    $line = $server.StandardOutput.ReadLine()
    if (-not $line) { throw 'Serwer testowy nie wypisał konfiguracji' }
    Write-Host "Serwer testowy: $line"
    $env:HANDDECK_TEST_SERVER = $line

    Write-Host '== Testy klienta Android przeciwko serwerowi .NET =='
    Push-Location "$root\android"
    try {
        & .\gradlew.bat testDebugUnitTest --tests 'app.handdeck.CrossPlatformTest' --tests 'app.handdeck.ConnectionManagerTest' --rerun-tasks --console=plain
        $code = $LASTEXITCODE
    } finally { Pop-Location }
    if ($code -ne 0) { throw "Testy międzyplatformowe nie powiodły się (kod $code)" }
    Write-Host 'OK: testy międzyplatformowe zakończone powodzeniem.'
} finally {
    try { $server.StandardInput.WriteLine('quit') } catch { }
    if (-not $server.WaitForExit(5000)) { $server.Kill() }
    Remove-Item Env:\HANDDECK_TEST_SERVER -ErrorAction SilentlyContinue
}
