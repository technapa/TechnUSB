param([switch]$Portable)
$ErrorActionPreference = 'Stop'
$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
if (!$dotnet) { $dotnet = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe' }
if (!(Test-Path -LiteralPath $dotnet)) { throw 'Installez le SDK .NET 10 pour compiler.' }
Push-Location $PSScriptRoot
try {
    if ($Portable) {
        # Native DLLs stay next to the exe: nothing is extracted to (and loaded from) the user-writable %TEMP% folder.
        & $dotnet publish TechnUSB.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=false -o dist\TechnUSB
    } else {
        & $dotnet build TechnUSB.csproj -c Release
    }
    if ($LASTEXITCODE -ne 0) { throw 'La compilation a échoué.' }
} finally { Pop-Location }
