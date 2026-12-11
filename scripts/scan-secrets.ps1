<#
  Skanuje repozytorium pod kątem przypadkowo zapisanych sekretów (hasła, tokeny, klucze prywatne). Pomija bin/obj/build/dist.
  Użycie: powershell -File scripts\scan-secrets.ps1   (kod wyjścia 1 = znaleziono podejrzane wpisy)
#>
$root = Split-Path $PSScriptRoot -Parent
$patterns = @(
    '-----BEGIN (RSA |EC |OPENSSH |)PRIVATE KEY-----',
    '(?i)(password|passwd|secret|api[_-]?key|token)\s*[:=]\s*["''][A-Za-z0-9+/=_\-]{12,}["'']',
    'AKIA[0-9A-Z]{16}',
    'ghp_[A-Za-z0-9]{30,}',
    '(?i)(store|key)Password\s*=\s*[A-Za-z0-9!@#%^&*_\-]{6,}\s*$'
)
$files = Get-ChildItem $root -Recurse -File -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -notmatch '\\(bin|obj|build|dist|\.gradle|\.git|\.idea|node_modules)\\' -and $_.Extension -notin '.png','.jpg','.apk','.exe','.dll','.jar','.zip','.ico','.pfx','.jks','.keystore' -and $_.Name -ne 'keystore.properties' -and $_.Name -ne 'scan-secrets.ps1' -and $_.Length -lt 2MB }
$hits = foreach ($f in $files) {
    foreach ($p in $patterns) {
        Select-String -Path $f.FullName -Pattern $p -ErrorAction SilentlyContinue | ForEach-Object { "{0}:{1}: {2}" -f $_.Path.Substring($root.Length + 1), $_.LineNumber, $_.Line.Trim().Substring(0, [Math]::Min(100, $_.Line.Trim().Length)) }
    }
}
if ($hits) { $hits; Write-Host "Znaleziono $(@($hits).Count) podejrzanych wpisów" -ForegroundColor Red; exit 1 }
Write-Host "Brak podejrzanych sekretów w $(@($files).Count) plikach" -ForegroundColor Green