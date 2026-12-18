<#
.SYNOPSIS
  Checks that a native-AOT binary's symbol file belongs to it, then archives the symbols for the release.

.DESCRIPTION
  Run by release.yml on the runner that built the binary (BL-6869, ADR-1655), because native AOT cannot
  cross-compile and each platform's symbols are read with that platform's own tools. A binary is
  released only with a symbol artefact that matches it, so a mismatch throws and the job fails.

  The matching identifier is, per platform:
    Windows  the CodeView record of curl.exe (PDB GUID and age) equals the GUID and age in the
             native curl.pdb's PDB info stream (stream 1 of its MSF container)
    Linux    the GNU build-id note of the binary equals that of the .dbg (readelf -n)
    macOS    every Mach-O UUID of the binary is a UUID of the .dSYM bundle (dwarfdump --uuid)

  The binary is read from -BinaryPath, or, with -PackagePath, from the tool package that carries it
  (tools/any/<rid>/<file name>), so the symbols are proved to belong to the binary a user installs.
  The symbols sit beside the native build's output: <binary>.pdb, <binary>.dbg or <binary>.dSYM in
  -SymbolsDirectory (the project's bin/Release/net10.0/<rid>/native folder, or a publish folder).

  The archive is <ArchiveName>.zip on Windows and <ArchiveName>.tar.gz elsewhere, in -OutputDirectory,
  holding the symbol file or bundle and symbols-id.txt, which names the binary and its identifier.
#>
[CmdletBinding()]
param(
    [string]$BinaryPath,
    [string]$PackagePath,
    [string]$RuntimeIdentifier,
    [Parameter(Mandatory)][string]$SymbolsDirectory,
    [Parameter(Mandatory)][string]$ArchiveName,
    [Parameter(Mandatory)][string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'

function Read-BinaryFromPackage([string]$Package, [string]$Rid, [string]$FileName) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path $Package).Path)
    try {
        $entry = $zip.Entries | Where-Object { $_.FullName -eq "tools/any/$Rid/$FileName" }
        if (-not $entry) { throw "$Package has no tools/any/$Rid/$FileName" }
        $target = Join-Path ([IO.Path]::GetTempPath()) ("symbols-" + [Guid]::NewGuid().ToString('N') + "-$FileName")
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $target, $true)
        return $target
    }
    finally { $zip.Dispose() }
}

# The PDB GUID and age a Windows binary asks for.
function Get-WindowsBinaryIdentifier([string]$Binary) {
    $stream = [IO.File]::OpenRead($Binary)
    try {
        $reader = [System.Reflection.PortableExecutable.PEReader]::new($stream)
        $codeView = $reader.ReadDebugDirectory() | Where-Object { $_.Type -eq [System.Reflection.PortableExecutable.DebugDirectoryEntryType]::CodeView } | Select-Object -First 1
        if (-not $codeView) { throw "$Binary has no CodeView debug directory entry" }
        $data = $reader.ReadCodeViewDebugDirectoryData($codeView)
        return "$($data.Guid.ToString('D').ToUpperInvariant())-$($data.Age)"
    }
    finally { $stream.Dispose() }
}

# The GUID and age in the PDB info stream of a native (MSF 7.00) program database.
function Get-WindowsSymbolsIdentifier([string]$Pdb) {
    $stream = [IO.File]::OpenRead($Pdb)
    try {
        $reader = [IO.BinaryReader]::new($stream)
        $magic = [Text.Encoding]::ASCII.GetString($reader.ReadBytes(30))
        if (-not $magic.StartsWith('Microsoft C/C++ MSF 7.00')) { throw "$Pdb is not a native program database" }
        $stream.Position = 32
        $blockSize = $reader.ReadUInt32()
        $stream.Position = 44
        $directoryBytes = $reader.ReadUInt32()
        $stream.Position = 52
        $blockMapAddress = $reader.ReadUInt32()
        $directoryBlockCount = [int][Math]::Ceiling($directoryBytes / $blockSize)
        $stream.Position = [long]$blockMapAddress * $blockSize
        $directoryBlocks = 1..$directoryBlockCount | ForEach-Object { $reader.ReadUInt32() }
        $directory = [IO.MemoryStream]::new()
        foreach ($block in $directoryBlocks) {
            $stream.Position = [long]$block * $blockSize
            $directory.Write($reader.ReadBytes($blockSize), 0, $blockSize)
        }
        $directory.Position = 0
        $directoryReader = [IO.BinaryReader]::new($directory)
        $streamCount = $directoryReader.ReadUInt32()
        $sizes = 1..$streamCount | ForEach-Object { $directoryReader.ReadUInt32() }
        $firstStreamBlocks = 0
        if ($sizes[0] -ne [uint32]::MaxValue) { $firstStreamBlocks = [int][Math]::Ceiling($sizes[0] / $blockSize) }
        if ($sizes[1] -eq [uint32]::MaxValue -or $sizes[1] -lt 28) { throw "$Pdb has no PDB info stream" }
        $directory.Position += 4 * $firstStreamBlocks
        $infoBlock = $directoryReader.ReadUInt32()
        $stream.Position = [long]$infoBlock * $blockSize
        $null = $reader.ReadUInt32()    # version
        $null = $reader.ReadUInt32()    # signature
        $age = $reader.ReadUInt32()
        $guid = [Guid]::new($reader.ReadBytes(16))
        return "$($guid.ToString('D').ToUpperInvariant())-$age"
    }
    finally { $stream.Dispose() }
}

function Get-LinuxBuildId([string]$File) {
    $notes = & readelf -n $File
    if ($LASTEXITCODE -ne 0) { throw "readelf -n $File failed" }
    $line = $notes | Where-Object { $_ -match 'Build ID:\s*([0-9a-fA-F]+)' } | Select-Object -First 1
    if (-not $line) { throw "$File has no GNU build-id note" }
    return $Matches[1].ToLowerInvariant()
}

function Get-MacUuids([string]$Path) {
    $lines = & dwarfdump --uuid $Path
    if ($LASTEXITCODE -ne 0) { throw "dwarfdump --uuid $Path failed" }
    $uuids = @($lines | ForEach-Object { if ($_ -match '^UUID:\s*([0-9A-Fa-f-]{36})') { $Matches[1].ToUpperInvariant() } })
    if ($uuids.Count -eq 0) { throw "$Path has no Mach-O UUID" }
    return $uuids
}

$ownBinary = $false
if ($PackagePath) {
    if (-not $BinaryPath) { throw '-BinaryPath names the binary inside the package when -PackagePath is given' }
    $binaryFile = Split-Path $BinaryPath -Leaf
    $BinaryPath = Read-BinaryFromPackage $PackagePath $RuntimeIdentifier $binaryFile
    $ownBinary = $true
}
if (-not (Test-Path -LiteralPath $BinaryPath -PathType Leaf)) { throw "no binary at $BinaryPath" }
$fileName = if ($PackagePath) { $binaryFile } else { Split-Path $BinaryPath -Leaf }
New-Item -ItemType Directory -Force $OutputDirectory | Out-Null
$staging = Join-Path ([IO.Path]::GetTempPath()) ("symbols-" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $staging | Out-Null

try {
    if ($IsWindows -or $env:OS -eq 'Windows_NT') {
        $symbolName = [IO.Path]::GetFileNameWithoutExtension($fileName) + '.pdb'
        $symbols = Join-Path $SymbolsDirectory $symbolName
        if (-not (Test-Path -LiteralPath $symbols -PathType Leaf)) { throw "no native symbols at ${symbols}: $fileName would ship without them" }
        $binaryId = Get-WindowsBinaryIdentifier $BinaryPath
        $symbolsId = Get-WindowsSymbolsIdentifier $symbols
        $identifier = $binaryId
        $match = $binaryId -eq $symbolsId
        $archive = Join-Path $OutputDirectory "$ArchiveName.zip"
        $copy = { Copy-Item -LiteralPath $symbols $staging }
    }
    elseif ($IsMacOS) {
        $symbols = Join-Path $SymbolsDirectory "$fileName.dSYM"
        if (-not (Test-Path -LiteralPath $symbols -PathType Container)) { throw "no dSYM bundle at ${symbols}: $fileName would ship without symbols" }
        $binaryUuids = Get-MacUuids $BinaryPath
        $symbolUuids = Get-MacUuids $symbols
        $identifier = $binaryUuids -join ','
        $symbolsId = $symbolUuids -join ','
        $match = @($binaryUuids | Where-Object { $_ -notin $symbolUuids }).Count -eq 0
        $binaryId = $identifier
        $archive = Join-Path $OutputDirectory "$ArchiveName.tar.gz"
        $copy = { Copy-Item -LiteralPath $symbols $staging -Recurse }
    }
    else {
        $symbols = Join-Path $SymbolsDirectory "$fileName.dbg"
        if (-not (Test-Path -LiteralPath $symbols -PathType Leaf)) { throw "no .dbg at ${symbols}: $fileName would ship without symbols" }
        $binaryId = Get-LinuxBuildId $BinaryPath
        $symbolsId = Get-LinuxBuildId $symbols
        $identifier = $binaryId
        $match = $binaryId -eq $symbolsId
        $archive = Join-Path $OutputDirectory "$ArchiveName.tar.gz"
        $copy = { Copy-Item -LiteralPath $symbols $staging }
    }

    Write-Host "$fileName identifier: $binaryId"
    Write-Host "$(Split-Path $symbols -Leaf) identifier: $symbolsId"
    if (-not $match) { throw "$(Split-Path $symbols -Leaf) does not belong to $fileName (binary $binaryId, symbols $symbolsId)" }

    & $copy
    Set-Content -LiteralPath (Join-Path $staging 'symbols-id.txt') -Value @("binary: $fileName", "identifier: $identifier") -Encoding utf8
    if (Test-Path $archive) { Remove-Item $archive }
    $archive = [IO.Path]::GetFullPath($archive)
    if ($archive.EndsWith('.zip')) {
        Compress-Archive -Path (Join-Path $staging '*') -DestinationPath $archive -CompressionLevel Optimal
    }
    else {
        & tar -czf $archive -C $staging .
        if ($LASTEXITCODE -ne 0) { throw "tar could not make $archive" }
    }
    Write-Host "Saved $archive ($((Get-Item $archive).Length) bytes)"
}
finally {
    Remove-Item $staging -Recurse -Force -ErrorAction SilentlyContinue
    if ($ownBinary) { Remove-Item $BinaryPath -Force -ErrorAction SilentlyContinue }
}
