$ErrorActionPreference = 'Stop'
$formatPath = Join-Path (Split-Path $PSScriptRoot -Parent) 'Scripts\Format.ps1'
$request = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes((@{
    DiskNumber=7; DiskId='test-only'; Serial='TEST'; DiskSize=16GB; FileSystem='exFAT'; Name='TEST'
} | ConvertTo-Json -Compress)))
$cases = @{
    valid = 0; changed = 1; boot = 1; internal = 1; readonly = 1; offline = 1; systempartition = 1; pagefile = 1
}
foreach ($case in $cases.Keys) {
    $wrapper = @'
$case = '__CASE__'
function Get-Disk {
    [pscustomobject]@{ Number=7; UniqueId=$(if ($case -eq 'changed') { 'other' } else { 'test-only' }); SerialNumber='TEST'; Size=16GB;
        IsBoot=($case -eq 'boot'); IsSystem=$false; IsReadOnly=($case -eq 'readonly'); IsOffline=($case -eq 'offline');
        BusType=$(if ($case -eq 'internal') { 'NVMe' } else { 'USB' }) }
}
function Get-Partition { [pscustomobject]@{ IsBoot=$false; IsSystem=($case -eq 'systempartition'); DriveLetter='T' } }
function Get-CimInstance { if ($case -eq 'pagefile') { [pscustomobject]@{ Name='T:\pagefile.sys' } } }
function Clear-Disk { throw 'TEST FAILURE: destructive operation reached' }
function Initialize-Disk { throw 'TEST FAILURE: destructive operation reached' }
function New-Partition { throw 'TEST FAILURE: destructive operation reached' }
function Format-Volume { throw 'TEST FAILURE: destructive operation reached' }
& '__PATH__' -Request '__REQUEST__' -ValidateOnly
exit $LASTEXITCODE
'@
    $wrapper = $wrapper.Replace('__CASE__', $case).Replace('__PATH__', $formatPath.Replace("'", "''")).Replace('__REQUEST__', $request)
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($wrapper))
    $output = & "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand $encoded 2>&1
    if ($LASTEXITCODE -ne $cases[$case] -or "$output" -match 'TEST FAILURE') { throw "Failed $case : $output" }
    Write-Output "PASS: elevated script guard - $case"
}
Write-Output '8 script checks passed. All storage commands mocked; validation only.'
