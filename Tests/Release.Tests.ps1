# Checks the portable package (dist\TechnUSB) and the build pipeline before anything is published.
param(
    [string]$DistPath = (Join-Path (Split-Path $PSScriptRoot -Parent) 'dist\TechnUSB'),
    [string]$Version = ''
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$failures = @()
$passed = 0
function Check([bool]$ok, [string]$description) {
    if ($ok) { Write-Output "PASS: $description"; $script:passed++ } else { $script:failures += "FAIL: $description" }
}

$exe = Join-Path $DistPath 'TechnUSB.exe'
Check (Test-Path -LiteralPath $exe) 'package contains TechnUSB.exe'
if (Test-Path -LiteralPath $exe) {
    $info = (Get-Item -LiteralPath $exe).VersionInfo
    # SignPath Foundation enforces product name and a stable product version (no "+commit" suffix).
    Check ($info.ProductName -ceq 'TechnUSB') "product name is TechnUSB (found '$($info.ProductName)')"
    Check ($info.ProductVersion -match '^\d+\.\d+\.\d+$') "product version is plain X.Y.Z (found '$($info.ProductVersion)')"
    if ($Version) { Check ($info.ProductVersion -ceq $Version) "product version matches $Version" }
}

# S-01: elevated scripts are embedded in the exe, never shipped as files an attacker could rewrite.
$scripts = @(Get-ChildItem -LiteralPath (Join-Path $DistPath 'Scripts') -File -Recurse -ErrorAction SilentlyContinue | ForEach-Object Name)
Check (($scripts -join ',') -ceq 'Inventory.ps1') "Scripts folder only holds Inventory.ps1 (found: $($scripts -join ', '))"
# S-04: native DLLs sit next to the exe instead of being extracted to the user-writable %TEMP%.
Check (Test-Path -LiteralPath (Join-Path $DistPath 'wpfgfx_cor3.dll')) 'native .NET DLLs are shipped next to the exe'
# Licence and documentation travel with the package.
$license = Join-Path $DistPath 'LICENSE'
Check ((Test-Path -LiteralPath $license) -and ((Get-Content -LiteralPath $license -TotalCount 1) -ceq 'MIT License')) 'package contains the MIT LICENSE'
Check (Test-Path -LiteralPath (Join-Path $DistPath 'LISEZ-MOI.md')) 'package contains LISEZ-MOI.md'
# No secret or signing key may ever be packaged.
$secrets = @(Get-ChildItem -LiteralPath $DistPath -File -Recurse -Force | Where-Object { $_.Name -match '\.(pfx|p12|pem|key|snk|p8)$|^\.env' })
Check ($secrets.Count -eq 0) "no key or secret file in the package (found: $($secrets.Name -join ', '))"

# Build pipeline: read-only, no signing or publishing step, actions pinned to full commit SHAs.
$workflow = Join-Path $root '.github\workflows\build.yml'
Check (Test-Path -LiteralPath $workflow) 'build workflow exists'
if (Test-Path -LiteralPath $workflow) {
    $text = Get-Content -Raw -LiteralPath $workflow
    $uses = @([regex]::Matches($text, '(?m)^\s*(?:-\s*)?uses:\s*(\S+)') | ForEach-Object { $_.Groups[1].Value })
    $unpinned = @($uses | Where-Object { $_ -notmatch '@[0-9a-f]{40}$' })
    Check ($uses.Count -gt 0 -and $unpinned.Count -eq 0) "every action is pinned to a commit SHA (unpinned: $($unpinned -join ', '))"
    Check ($text -match '(?m)^permissions:\s*\r?\n\s+contents:\s*read\s*$') 'workflow default permission is contents: read'
    Check ($text -notmatch ':\s*write\b') 'workflow never requests a write permission'
    Check ($text -notmatch '(?i)signpath|secrets\.') 'workflow has no signing step and uses no secret'
    Check ($text -match 'Tests/TechnUSB.Tests.csproj' -and $text -match 'FormatGuard.Tests.ps1' -and $text -match 'Release.Tests.ps1') 'workflow runs all test suites before upload'
}
foreach ($suite in 'FormatGuard.Tests.ps1', 'Release.Tests.ps1') {
    $last = @(Get-Content -LiteralPath (Join-Path $PSScriptRoot $suite) | Where-Object { $_.Trim() })[-1]
    Check ($last.Trim() -ceq 'exit 0') "$suite ends with an explicit exit 0 (found '$last')"
}
Check (-not (Test-Path -LiteralPath (Join-Path $root '.signpath'))) 'no SignPath configuration left in the repository'
$readme = Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $root 'README.md')
Check ($readme -match '\[MIT License\]\(LICENSE\)' -and $readme -match '\[licence MIT\]\(LICENSE\)') 'README links the MIT licence (EN and FR)'
Check ($readme -notmatch 'SignPath') 'README makes no code signing promise'
# S-13: a security policy tells reporters how to disclose privately, in both languages.
$policyPath = Join-Path $root 'SECURITY.md'
Check (Test-Path -LiteralPath $policyPath) 'SECURITY.md exists'
if (Test-Path -LiteralPath $policyPath) {
    $policy = Get-Content -Raw -Encoding UTF8 -LiteralPath $policyPath
    Check ($policy -match [regex]::Escape('https://github.com/technapa/TechnUSB/security/advisories/new')) 'SECURITY.md points to GitHub private vulnerability reporting'
    Check ($policy -match '(?m)^## English' -and $policy -match '(?m)^## Français') 'SECURITY.md is written in English and French'
    Check ($policy -notmatch '[\w.+-]+@[\w-]+\.[\w.]+') 'SECURITY.md publishes no e-mail address'
}
# Validation status must reflect the real USB tests (FAT32, exFAT, NTFS) instead of the old "nothing formatted" claim.
Check ($readme -notmatch 'No disk has been formatted' -and $readme -notmatch 'Aucun disque n.a été formaté') 'README no longer claims that no disk was ever formatted'
Check ($readme -match 'FAT32, exFAT and NTFS' -and $readme -match 'FAT32, exFAT et NTFS') 'README states the formats validated on a real USB drive (EN and FR)'
Check ($readme -match [regex]::Escape('Demande expirée') -and $readme -notmatch 'Still to check by hand' -and $readme -notmatch 'Reste à vérifier à la main') 'README records the request-expired check as verified (S-05)'
Check ($readme -match '\[security policy\]\(SECURITY\.md\)' -and $readme -match '\[politique de sécurité\]\(SECURITY\.md\)') 'README links the security policy (EN and FR)'

if ($failures.Count -gt 0) { $failures | ForEach-Object { Write-Output $_ }; throw "$($failures.Count) release check(s) failed." }
Write-Output "$passed release checks passed."
# Explicit success code: callers such as GitHub Actions otherwise reuse the last child process exit code.
exit 0
