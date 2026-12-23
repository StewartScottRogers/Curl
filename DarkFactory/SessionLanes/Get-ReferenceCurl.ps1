# Gives the path of the official curl 8.24.0 for Windows that lanes measure against, downloading it once and checking its SHA-256.
# curl.se publishes no build for Linux or macOS: there, measure against a curl 8.24.0 built from source.
# Usage: pwsh -NoProfile -File Get-ReferenceCurl.ps1
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'SessionLanePaths.ps1')
if (-not (Test-FactoryOnWindows)) { throw 'curl.se publishes its 8.24.0 build for Windows only; build curl 8.24.0 from source here.' }
$name = 'curl-8.24.0_1-win64-mingw'
$zipHash = '12ebcfb9d525207a0857bebbaa06e7d5864cce0c862ea8b26aaa58ee70698d4a'
$exeHash = 'e89ae4f459552197bef2d1b15f310b4e844a05de01a7eaacb9fc9ceea123c83b'
$folder = Join-Path (Get-FactoryDataDir) 'reference/curl-8.24.0'
$exe = Join-Path $folder "$name/bin/curl.exe"
if (-not (Test-Path -LiteralPath $exe)) {
    $null = New-Item -ItemType Directory -Force -Path $folder
    $zip = Join-Path $folder "$name.zip"
    $ProgressPreference = 'SilentlyContinue'
    Invoke-WebRequest -UseBasicParsing -Uri "https://curl.se/windows/dl-8.24.0_1/$name.zip" -OutFile $zip
    if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -ne $zipHash) { Remove-Item -LiteralPath $zip; throw 'The downloaded curl does not have the expected SHA-256; it was deleted.' }
    Expand-Archive -LiteralPath $zip -DestinationPath $folder -Force
}
if ((Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash -ne $exeHash) { throw "$exe is not the published curl 8.24.0." }
$exe
