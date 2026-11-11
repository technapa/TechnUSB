param([switch]$Portable)
$ErrorActionPreference = 'Stop'
$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
if (!$dotnet) { $dotnet = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe' }
if (!(Test-Path -LiteralPath $dotnet)) { throw 'Installez le SDK .NET 10 pour compiler.' }
Push-Location $PSScriptRoot
try {
    if ($Portable) {
        & $dotnet publish TechnUSB.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist\TechnUSB
    } else {
        & $dotnet build TechnUSB.csproj -c Release
    }
    if ($LASTEXITCODE -ne 0) { throw 'La compilation a échoué.' }
} finally { Pop-Location }
