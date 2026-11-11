$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$disks = @(Get-Disk)
$hardware = @(Get-CimInstance Win32_DiskDrive)
$partitions = @(Get-Partition)
$volumes = @(Get-Volume | Where-Object { $_.DriveLetter -match '^[A-Z]$' -and $_.DriveType -in @('Fixed','Removable') })
$result = @(foreach ($v in $volumes) {
    $p = $partitions | Where-Object DriveLetter -eq $v.DriveLetter | Select-Object -First 1
    $d = $disks | Where-Object Number -eq $p.DiskNumber | Select-Object -First 1
    if (!$p -or !$d) { continue }
    $hw = $hardware | Where-Object Index -eq $d.Number | Select-Object -First 1
    $usbId = ''
    $node = [string]$hw.PNPDeviceID
    for ($i=0; $i -lt 8 -and $node; $i++) {
        if ($node -match 'VID_([0-9A-F]{4})&PID_([0-9A-F]{4})') { $usbId = 'VID_' + $Matches[1] + ' PID_' + $Matches[2]; break }
        $parent = Get-PnpDeviceProperty -InstanceId $node -KeyName 'DEVPKEY_Device_Parent' -ErrorAction SilentlyContinue
        $node = [string]$parent.Data
    }
    [pscustomobject]@{
        Letter=[string]$v.DriveLetter; Name=[string]$v.FileSystemLabel; FileSystem=[string]$v.FileSystem
        Size=[long]$v.Size; Free=[long]$v.SizeRemaining; DiskNumber=[int]$d.Number; PartitionNumber=[int]$p.PartitionNumber
        DiskId=[string]$d.UniqueId; VolumeId=[string]$v.UniqueId; Model=[string]$d.FriendlyName
        Vendor=[string]$hw.Manufacturer; Serial=([string]$d.SerialNumber).Trim(); Revision=[string]$hw.FirmwareRevision
        Bus=[string]$d.BusType; PnpId=[string]$hw.PNPDeviceID; UsbId=$usbId
        DiskSize=[long]$d.Size; SectorSize=[int]$d.LogicalSectorSize
        Removable=($v.DriveType -eq 'Removable'); External=($d.BusType -in @('USB','SD','MMC','1394'))
        Protected=([bool]$d.IsBoot -or [bool]$d.IsSystem -or [bool]$p.IsBoot -or [bool]$p.IsSystem)
        ReadOnly=([bool]$d.IsReadOnly -or [bool]$p.IsReadOnly)
    }
})
ConvertTo-Json -InputObject $result -Depth 4 -Compress
