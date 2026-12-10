param([Parameter(Mandatory=$true)][string]$Letter, [Parameter(Mandatory=$true)][string]$Token, [Parameter(Mandatory=$true)][string]$UserSid, [switch]$ValidateOnly)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
try {
    # Elevated: use only Windows' own modules, never commands auto-loaded from user-writable module folders.
    $PSModuleAutoLoadingPreference = 'None'
    $env:PSModulePath = "$PSHOME\Modules"
    foreach ($m in @('Microsoft.PowerShell.Management', 'Microsoft.PowerShell.Utility')) { Import-Module -Name "$PSHOME\Modules\$m\$m.psd1" -ErrorAction Stop }
    if ($Letter -cnotmatch '^[A-Z]$') { throw 'Lettre de lecteur invalide.' }
    if ($Token -cnotmatch '^[0-9a-f]{32}$') { throw 'Jeton invalide.' }
    if ($UserSid -cnotmatch '^S-1-\d+(-\d+){1,14}$') { throw 'Compte invalide.' }
    $sid = New-Object System.Security.Principal.SecurityIdentifier($UserSid)
    # Windows folders come from the system, never from environment variables the user can override.
    $windows = [Environment]::GetFolderPath('Windows')
    $chkdsk = Join-Path ([Environment]::SystemDirectory) 'chkdsk.exe'
    $output = Join-Path $windows "Temp\TechnUSB-chkdsk-$Token.txt"
    if ($ValidateOnly) { Write-Output 'Validation OK. Aucune modification.'; exit 0 }
    $security = New-Object System.Security.AccessControl.FileSecurity
    $security.SetAccessRuleProtection($true, $false)
    foreach ($admin in @('S-1-5-32-544', 'S-1-5-18')) {
        $security.AddAccessRule((New-Object System.Security.AccessControl.FileSystemAccessRule((New-Object System.Security.Principal.SecurityIdentifier($admin)), 'FullControl', 'Allow')))
    }
    $security.AddAccessRule((New-Object System.Security.AccessControl.FileSystemAccessRule($sid, 'Read, Delete', 'Allow')))
    # CreateNew refuses any existing file or link, and the file is born with its final permissions:
    # a pre-planted name cannot redirect the elevated write, and no other account can read or change the report.
    $stream = New-Object System.IO.FileStream($output, [IO.FileMode]::CreateNew, [Security.AccessControl.FileSystemRights]::Write, [IO.FileShare]::None, 4096, [IO.FileOptions]::None, $security)
    try {
        # CHKDSK writes redirected output in the Windows ANSI code page: decode it with that page.
        [Console]::OutputEncoding = [Text.Encoding]::GetEncoding([Globalization.CultureInfo]::CurrentCulture.TextInfo.ANSICodePage)
        # No /F, /R, /X or /scan: read-only check, no repair or scheduled repair.
        $report = (& $chkdsk "$($Letter):" 2>&1 | Out-String)
        $code = $LASTEXITCODE
        $bytes = [Text.Encoding]::UTF8.GetBytes($report)
        $stream.Write($bytes, 0, $bytes.Length)
    } finally { $stream.Dispose() }
    exit $code
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 90
}
