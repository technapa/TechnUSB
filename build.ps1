param([switch]$Portable)
$ErrorActionPreference = 'Stop'
$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
if (!$dotnet) { $dotnet = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe' }
if (!(Test-Path -LiteralPath $dotnet)) { throw 'Installez le SDK .NET 10 pour compiler.' }
Push-Location $PSScriptRoot
try {
    if ($Portable) {
        # Start from an empty folder: a stale file from an older build must never end up in a release.
        if (Test-Path -LiteralPath 'dist\TechnUSB') { Remove-Item -LiteralPath 'dist\TechnUSB' -Recurse -Force }
        # Native DLLs stay next to the exe: nothing is extracted to (and loaded from) the user-writable %TEMP% folder.
        & $dotnet publish TechnUSB.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=false -o dist\TechnUSB
        if ($LASTEXITCODE -ne 0) { throw 'La compilation a échoué.' }
        Copy-Item -LiteralPath 'LICENSE' -Destination 'dist\TechnUSB\LICENSE'
        Copy-Item -LiteralPath 'README.md' -Destination 'dist\TechnUSB\LISEZ-MOI.md'
    } else {
        & $dotnet build TechnUSB.csproj -c Release
        if ($LASTEXITCODE -ne 0) { throw 'La compilation a échoué.' }
    }
} finally { Pop-Location }
