<#
.SYNOPSIS
    Proves the packed Surly.Curl.Api and Surly.Libcurl packages work in a native AOT application (BL-6870).

.DESCRIPTION
    Packs Curl.Api and Libcurl into a temporary feed, restores the AotConsumer project from that feed
    (it references the packages by version, never by project), publishes it with PublishAot=true for the
    runtime identifier, fails on any IL2xxx or IL3xxx warning and on any other warning in the publish output
    but dsymutil's missing clang module cache on macOS, then runs the native binary, which does a loopback transfer through each package and exits 0
    only on success. Runs under Windows PowerShell and PowerShell 7 (pwsh) on Windows, Linux and macOS.

.PARAMETER RuntimeIdentifier
    The runtime to publish for. Defaults to the one of the machine running the script.

.PARAMETER Version
    The package version to pack and consume. Defaults to a unique prerelease so no cached copy is reused.

.PARAMETER PublishDirectory
    Publishes into this folder, which is kept after the run, so a caller (Test-NativeAotDebugging.ps1, BL-6871)
    can examine the native binary and its symbols. Defaults to a folder in the temporary work folder.

.PARAMETER KeepWork
    Keeps the temporary folder (feed, package cache, publish output) instead of deleting it.
#>
[CmdletBinding()]
param(
    [string] $RuntimeIdentifier = '',
    [string] $Version = ('0.0.0-aotconsumer.' + [DateTime]::UtcNow.ToString('yyyyMMddHHmmss')),
    [switch] $KeepWork,
    [string] $PublishDirectory = ''
)

$ErrorActionPreference = 'Stop'

$consumerDirectory = $PSScriptRoot
$repositoryRoot = (Resolve-Path (Join-Path $consumerDirectory '../..')).Path

if (-not $RuntimeIdentifier) {
    # Windows PowerShell 5.1 has no $IsWindows and no usable RuntimeIdentifier, so ask the platform directly.
    $platform = [System.Runtime.InteropServices.OSPlatform]
    $architecture = ([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture).ToString().ToLowerInvariant()
    $operatingSystem = if ([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform($platform::Windows)) { 'win' }
                       elseif ([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform($platform::OSX)) { 'osx' }
                       else { 'linux' }
    $RuntimeIdentifier = "$operatingSystem-$architecture"
}
# The AOT linker finds MSVC through vswhere, which must be on PATH on Windows.
if ($env:OS -eq 'Windows_NT') {
    $installer = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer'
    if ((Test-Path $installer) -and ($env:PATH -notlike "*$installer*")) { $env:PATH = "$installer;$env:PATH" }
}

$work = Join-Path ([IO.Path]::GetTempPath()) ('aot-consumer-' + [Guid]::NewGuid().ToString('N'))
$feed = Join-Path $work 'feed'
$packages = Join-Path $work 'packages'
$publish = if ($PublishDirectory) { [IO.Path]::GetFullPath($PublishDirectory) } else { Join-Path $work 'publish' }
New-Item -ItemType Directory -Force $feed, $packages, $publish | Out-Null

function Invoke-Dotnet {
    param([string[]] $Arguments)
    # Windows PowerShell 5.1 turns a native command's stderr into an error record; the exit code is the check.
    $ErrorActionPreference = 'Continue'
    Write-Host "dotnet $($Arguments -join ' ')"
    $output = & dotnet @Arguments 2>&1 | ForEach-Object { "$_" }
    $output | ForEach-Object { Write-Host $_ }
    if ($LASTEXITCODE -ne 0) { throw "dotnet $($Arguments[0]) failed with exit code $LASTEXITCODE" }
    return $output
}

try {
    Write-Host "== Packing Surly.Curl.Api and Surly.Libcurl $Version into $feed"
    foreach ($project in 'Hosts/Api/Curl.Api', 'Hosts/Libcurl/Libcurl') {
        Invoke-Dotnet @('pack', (Join-Path $repositoryRoot $project), '-c', 'Release', "-p:Version=$Version",
            '-p:BundledProjectReferencesPrivateAssets=all', '-o', $feed) | Out-Null
    }
    foreach ($name in "Surly.Curl.Api.$Version.nupkg", "Surly.Libcurl.$Version.nupkg") {
        if (-not (Test-Path (Join-Path $feed $name))) { throw "the pack did not make $name" }
    }

    Write-Host "== Publishing AotConsumer native AOT for $RuntimeIdentifier"
    # RestorePackagesPath keeps the consumer's restore apart from the global cache, so a package of the
    # same version from an earlier run can never stand in for the one just packed.
    # Every warning fails the check, as -warnaserror did, but the publish itself runs without -warnaserror: on
    # macOS dsymutil warns that the clang module cache (*.pcm) the platform's static libraries were built with
    # is missing on the runner, and -warnaserror made that, a note about the build machine that no change to
    # Curl can remove, fail the publish (BL-6874). That one warning is the only one let through.
    $publishOutput = Invoke-Dotnet @('publish', (Join-Path $consumerDirectory 'AotConsumer.csproj'), '-c', 'Release',
        '-r', $RuntimeIdentifier, '-p:PublishAot=true', "-p:SurlyVersion=$Version",
        "-p:RestoreAdditionalProjectSources=$feed", "-p:RestorePackagesPath=$packages",
        '-o', $publish)

    $trimWarnings = @($publishOutput | Where-Object { $_ -match '\bIL[23]\d{3}\b' })
    if ($trimWarnings.Count -gt 0) {
        throw ("the publish reported AOT or trim warnings:`n" + (($trimWarnings | Select-Object -Unique) -join "`n"))
    }
    $warnings = @($publishOutput | Where-Object { $_ -cmatch '(^|\s|:)warning( [A-Za-z]+\d+)?\s*:' } |
        Where-Object { $_ -notmatch '\.pcm: No such file or directory' })
    if ($warnings.Count -gt 0) {
        throw ("the publish reported warnings:`n" + (($warnings | Select-Object -Unique) -join "`n"))
    }

    Write-Host '== Running the published binary'
    $binary = Join-Path $publish ($(if ($env:OS -eq 'Windows_NT') { 'AotConsumer.exe' } else { 'AotConsumer' }))
    if (-not (Test-Path $binary)) { throw "the publish made no $binary" }
    if (-not ($env:OS -eq 'Windows_NT')) { & chmod +x $binary }
    # No .NET runtime may be needed: the binary is native.
    $env:DOTNET_ROOT = Join-Path $work 'no-dotnet-runtime'
    & $binary
    if ($LASTEXITCODE -ne 0) { throw "AotConsumer exited with $LASTEXITCODE" }

    Write-Host "PASS: AotConsumer published native AOT for $RuntimeIdentifier with no AOT or trim warnings, and both transfers succeeded."
}
finally {
    if ($KeepWork) { Write-Host "Work folder kept: $work" }
    else { Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue }
}
