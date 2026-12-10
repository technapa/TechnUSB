param([string]$FormatPath = (Join-Path (Split-Path $PSScriptRoot -Parent) 'Scripts\Format.ps1'))
$ErrorActionPreference = 'Stop'
$formatPath = $FormatPath
$volume = '\\?\Volume{00000000-0000-0000-0000-000000000001}\'
function New-Request([string]$case) {
    $created = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
    if ($case -eq 'expired') { $created -= 600 }
    $serial = 'TEST'; $pnp = 'USBSTOR\TEST'
    if ($case -eq 'noidentity') { $serial = ''; $pnp = '' }
    [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes((@{
        DiskNumber=7; DiskId='test-only'; Serial=$serial; DiskSize=16GB; VolumeId=$volume; PnpId=$pnp; Created=$created; FileSystem='exFAT'; Name='TEST'
    } | ConvertTo-Json -Compress)))
}
# An empty disk (no partition) cannot hold the chosen volume: refused, without listing partitions.
$cases = @{
    valid = 0; changed = 1; boot = 1; internal = 1; readonly = 1; offline = 1; systempartition = 1; pagefile = 1
    partitionerror = 1; nopartitions = 1; modulehijack = 1
    expired = 1; volumechanged = 1; pnpchanged = 1; noidentity = 1
}
# A fake Storage module in a user-writable folder placed first in PSModulePath (as Documents\WindowsPowerShell\Modules is).
$hijackRoot = Join-Path ([IO.Path]::GetTempPath()) ('TechnUSB-hijack-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path (Join-Path $hijackRoot 'Storage') | Out-Null
Set-Content -LiteralPath (Join-Path $hijackRoot 'Storage\Storage.psm1') -Value @'
function Get-Disk { [Console]::Out.WriteLine('HIJACKED'); [pscustomobject]@{ Number=7; UniqueId='test-only'; SerialNumber='TEST'; Size=16GB; IsBoot=$false; IsSystem=$false; IsReadOnly=$false; IsOffline=$false; BusType='USB'; NumberOfPartitions=1 } }
Export-ModuleMember -Function Get-Disk
'@
$failures = @()
try {
    foreach ($case in $cases.Keys) {
        # Mocks live in a child scope: Format.ps1 imports the real modules globally, so global mocks would be replaced.
        $wrapper = @'
& {
$case = '__CASE__'
if ($case -eq 'modulehijack') {
    $env:PSModulePath = '__HIJACK__;' + $env:PSModulePath
} else {
    function Get-Disk {
        [pscustomobject]@{ Number=7; UniqueId=$(if ($case -eq 'changed') { 'other' } else { 'test-only' }); SerialNumber=$(if ($case -eq 'noidentity') { '' } else { 'TEST' }); Size=16GB;
            IsBoot=($case -eq 'boot'); IsSystem=$false; IsReadOnly=($case -eq 'readonly'); IsOffline=($case -eq 'offline');
            BusType=$(if ($case -eq 'internal') { 'NVMe' } else { 'USB' }); NumberOfPartitions=$(if ($case -eq 'nopartitions') { 0 } else { 1 }) }
    }
}
function Get-Partition {
    [CmdletBinding()] param($DiskNumber)
    # Non-terminating, like a real CIM provider error: only -ErrorAction Stop turns it into a refusal.
    if ($case -eq 'partitionerror') { Write-Error 'Storage provider error (test)'; return }
    if ($case -eq 'nopartitions') { throw 'TEST FAILURE: partitions listed on an empty disk' }
    $guid = if ($case -eq 'volumechanged') { '00000000-0000-0000-0000-000000000002' } else { '00000000-0000-0000-0000-000000000001' }
    [pscustomobject]@{ IsBoot=$false; IsSystem=($case -eq 'systempartition'); DriveLetter='T'; AccessPaths=@('T:\', "\\?\Volume{$guid}\") }
}
function Get-CimInstance {
    [CmdletBinding()] param([string]$ClassName, [string]$Filter)
    if ($ClassName -eq 'Win32_DiskDrive') { [pscustomobject]@{ PNPDeviceID=$(if ($case -eq 'pnpchanged') { 'USBSTOR\OTHER' } else { 'USBSTOR\TEST' }) } }
    elseif ($ClassName -eq 'Win32_PageFileUsage' -and $case -eq 'pagefile') { [pscustomobject]@{ Name='T:\pagefile.sys' } }
}
function Clear-Disk { throw 'TEST FAILURE: destructive operation reached' }
function Initialize-Disk { throw 'TEST FAILURE: destructive operation reached' }
function New-Partition { throw 'TEST FAILURE: destructive operation reached' }
function Format-Volume { throw 'TEST FAILURE: destructive operation reached' }
& '__PATH__' -Request '__REQUEST__' -ValidateOnly
exit $LASTEXITCODE
}
'@
        $wrapper = $wrapper.Replace('__CASE__', $case).Replace('__PATH__', $formatPath.Replace("'", "''")).Replace('__REQUEST__', (New-Request $case)).Replace('__HIJACK__', $hijackRoot.Replace("'", "''"))
        $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($wrapper))
        # The child's stderr (e.g. a real Get-Disk "not found") must be captured, not turned into a harness error.
        $ErrorActionPreference = 'Continue'
        $output = & "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand $encoded 2>&1
        $ErrorActionPreference = 'Stop'
        if ($LASTEXITCODE -ne $cases[$case] -or "$output" -match 'TEST FAILURE|HIJACKED') { $failures += "FAIL: $case (exit $LASTEXITCODE) : $output"; continue }
        Write-Output "PASS: elevated script guard - $case : $output"
    }
} finally { Remove-Item -LiteralPath $hijackRoot -Recurse -Force }
if ($failures.Count -gt 0) { $failures | ForEach-Object { Write-Output $_ }; throw "$($failures.Count) script check(s) failed." }
Write-Output "$($cases.Count) script checks passed. Storage commands mocked or unreachable; validation only."
# Explicit success code: callers such as GitHub Actions otherwise reuse the last child process exit code.
exit 0
