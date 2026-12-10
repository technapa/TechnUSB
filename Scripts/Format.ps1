param([Parameter(Mandatory=$true)][string]$Request, [switch]$ValidateOnly)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
try {
    # Elevated: use only Windows' own modules, never commands auto-loaded from user-writable module folders.
    $PSModuleAutoLoadingPreference = 'None'
    $env:PSModulePath = "$PSHOME\Modules"
    foreach ($m in @('Microsoft.PowerShell.Management', 'Microsoft.PowerShell.Utility', 'CimCmdlets', 'Storage')) { Import-Module -Name "$PSHOME\Modules\$m\$m.psd1" -ErrorAction Stop }
    $r = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($Request)) | ConvertFrom-Json
    if ($r.FileSystem -cnotin @('FAT32','exFAT','NTFS')) { throw 'Format non pris en charge.' }
    $max = 32
    if ($r.FileSystem -eq 'FAT32') { $max = 11 }
    if ($r.FileSystem -eq 'exFAT') { $max = 15 }
    if ([string]::IsNullOrWhiteSpace($r.Name) -or $r.Name.Length -gt $max -or $r.Name -match '[\x00-\x1f\\/:*?"<>|+.,;=\[\]]') { throw 'Nom invalide.' }
    if ([string]::IsNullOrWhiteSpace($r.DiskId)) { throw 'Identité du disque inconnue.' }
    # The request is only valid for 2 minutes: a UAC prompt left open cannot format a disk swapped in meanwhile.
    $age = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds() - [long]$r.Created
    if ($null -eq $r.Created -or $age -lt -60 -or $age -gt 120) { throw 'Demande expirée, relancez le formatage.' }
    if ([string]$r.VolumeId -notmatch '^\\\\\?\\Volume\{[0-9A-Fa-f-]{36}\}\\$') { throw 'Volume choisi inconnu.' }
    if ([string]::IsNullOrWhiteSpace($r.Serial) -and [string]::IsNullOrWhiteSpace($r.PnpId)) { throw 'Identité du disque incomplète (ni numéro de série ni chemin matériel). Formatage refusé.' }
    $d = Get-Disk -Number ([int]$r.DiskNumber)
    if ($d.UniqueId -cne $r.DiskId -or $d.Size -ne [long]$r.DiskSize -or ([string]$d.SerialNumber).Trim() -cne $r.Serial) { throw 'Le disque a changé. Formatage refusé.' }
    if ($d.IsBoot -or $d.IsSystem -or $d.IsReadOnly -or $d.IsOffline -or $d.BusType -notin @('USB','SD','MMC','1394')) { throw 'Disque interne ou protégé. Formatage refusé.' }
    # Only a disk that reports no partition may skip the listing; any listing error refuses the format (fail closed).
    if ($d.NumberOfPartitions -eq 0) { $partitions = @() } else { $partitions = @(Get-Partition -DiskNumber $d.Number -ErrorAction Stop) }
    if (@($partitions | Where-Object { $_.IsBoot -or $_.IsSystem }).Count -gt 0) { throw 'Partition système détectée.' }
    # The volume chosen in the application must still be on this disk: an identical stick swapped in has other volume IDs.
    if (@($partitions | Where-Object { @($_.AccessPaths) -contains [string]$r.VolumeId }).Count -eq 0) { throw "Le volume choisi n'est plus sur ce disque. Formatage refusé." }
    if (-not [string]::IsNullOrWhiteSpace($r.PnpId)) {
        $hw = @(Get-CimInstance -ClassName Win32_DiskDrive -Filter "Index = $([int]$d.Number)" -ErrorAction Stop)
        if ($hw.Count -ne 1 -or [string]$hw[0].PNPDeviceID -ne [string]$r.PnpId) { throw 'Le disque a changé (chemin matériel différent). Formatage refusé.' }
    }
    # Refuse pagefile/crash-dump volumes as well, even on external non-boot disks.
    $pages = @(Get-CimInstance -ClassName Win32_PageFileUsage -ErrorAction Stop)
    foreach ($p in $partitions) {
        if ($p.DriveLetter -match '^[A-Z]$' -and @($pages | Where-Object { $_.Name.StartsWith(([string]$p.DriveLetter + ':'), [StringComparison]::OrdinalIgnoreCase) }).Count -gt 0) { throw "Un fichier d'échange se trouve sur ce disque." }
    }
    if ($r.FileSystem -eq 'FAT32' -and $d.Size -gt 32GB) { throw 'FAT32 limité à 32 Gio dans TechnUSB.' }
    if ($ValidateOnly) { Write-Output 'Validation OK. Aucune modification.'; exit 0 }
    # The selected CIM disk object preserves its identity through the destructive operation.
    $d | Clear-Disk -RemoveData -RemoveOEM -Confirm:$false
    $fresh = Get-Disk -Number $d.Number
    if ($fresh.UniqueId -cne $r.DiskId -or $fresh.Size -ne [long]$r.DiskSize) { throw 'Le disque a changé pendant le formatage.' }
    if ($fresh.PartitionStyle -eq 'RAW') { $fresh | Initialize-Disk -PartitionStyle GPT -PassThru | Out-Null }
    elseif ($fresh.PartitionStyle -ne 'GPT') { throw 'Impossible de créer la table GPT.' }
    $partition = $fresh | New-Partition -UseMaximumSize -AssignDriveLetter
    $partition | Format-Volume -FileSystem $r.FileSystem -NewFileSystemLabel $r.Name -Confirm:$false -Force | Out-Null
    exit 0
} catch {
    if ($ValidateOnly) { Write-Output $_.Exception.Message; exit 1 }
    Add-Type -AssemblyName PresentationFramework
    [System.Windows.MessageBox]::Show($_.Exception.Message, 'TechnUSB — formatage interrompu', 'OK', 'Error') | Out-Null
    exit 1
}
