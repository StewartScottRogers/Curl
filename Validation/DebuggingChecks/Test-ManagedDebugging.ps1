<#
.SYNOPSIS
    Test A (BL-6871): proves a developer can debug the managed Surly.Curl.Api and Surly.Libcurl packages.

.DESCRIPTION
    Packs Curl.Api and Libcurl (or takes the packages of -FeedDirectory) and fails unless, for each package:
      1. a .snupkg sits beside the .nupkg and holds a portable PDB for every assembly in the .nupkg;
      2. each PDB belongs to its assembly: the PDB id (GUID and stamp) equals the assembly's CodeView record;
      3. each PDB carries Source Link JSON that maps its documents to
         https://raw.githubusercontent.com/StewartScottRogers/Curl/<commit>/*, and the commit is the one
         the nuspec's <repository> element names;
      4. the main assembly's PDB has sequence points, which is what breakpoints and stepping bind to;
      5. with -ResolveSourceUrl, the Source Link URL of a known source file answers 200 (the commit is pushed).
    Then a normal JIT application (the AotConsumer project published without PublishAot) is run against the
    packed packages with DOTNET_JitDisasm set, and the script fails unless the JIT printed machine code for a
    method of each package (managed disassembly). The interactive steps (Visual Studio, VS Code) are in
    Documentation/Developer/Debugging-NuGet-And-Native-AOT.md. Test B (Test-NativeAotDebugging.ps1) is the
    separate check of the Native AOT binary; this test never stands in for it.

    Needs PowerShell 7 (pwsh): it reads PE and PDB files with System.Reflection.Metadata.

.PARAMETER FeedDirectory
    A folder already holding the .nupkg and .snupkg files of Surly.Curl.Api and Surly.Libcurl at -Version.
    Omitted, the script packs them into a temporary folder.

.PARAMETER Version
    The package version to pack and consume. Defaults to a unique prerelease.

.PARAMETER ResolveSourceUrl
    Also requires the Source Link URL of a known source file to answer 200, so the commit must be pushed.

.PARAMETER KeepWork
    Keeps the temporary folder.
#>
[CmdletBinding()]
param(
    [string] $FeedDirectory = '',
    [string] $Version = ('0.0.0-managed.' + [DateTime]::UtcNow.ToString('yyyyMMddHHmmss')),
    [switch] $ResolveSourceUrl,
    [switch] $KeepWork
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$consumerProject = Join-Path $repositoryRoot 'Validation/AotConsumer/AotConsumer.csproj'
$sourceLinkKind = [Guid]'CC110556-A091-4D38-9FEC-25AB9A351A6A'
$rawPrefix = 'https://raw.githubusercontent.com/StewartScottRogers/Curl/'

$work = Join-Path ([IO.Path]::GetTempPath()) ('managed-debugging-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $work | Out-Null
$failures = [Collections.Generic.List[string]]::new()
function Add-Failure([string] $Message) { Write-Host "FAIL: $Message"; $failures.Add($Message) }

function Invoke-Dotnet {
    param([string[]] $Arguments, [hashtable] $Environment = @{})
    $ErrorActionPreference = 'Continue'
    Write-Host "dotnet $($Arguments -join ' ')"
    foreach ($name in $Environment.Keys) { Set-Item "env:$name" $Environment[$name] }
    try { $output = & dotnet @Arguments 2>&1 | ForEach-Object { "$_" } }
    finally { foreach ($name in $Environment.Keys) { Remove-Item "env:$name" -ErrorAction SilentlyContinue } }
    $output | ForEach-Object { Write-Host $_ }
    if ($LASTEXITCODE -ne 0) { throw "dotnet $($Arguments[0]) failed with exit code $LASTEXITCODE" }
}

function Open-Zip([string] $Path) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    return [IO.Compression.ZipFile]::OpenRead($Path)
}

function Copy-EntryToMemory($Entry) {
    $memory = [IO.MemoryStream]::new()
    $stream = $Entry.Open()
    try { $stream.CopyTo($memory) } finally { $stream.Dispose() }
    $memory.Position = 0
    return $memory
}

# The PDB id (16-byte GUID then 4-byte stamp) the assembly asks for, from its CodeView record.
function Get-AssemblyPdbId([IO.Stream] $Assembly) {
    $reader = [System.Reflection.PortableExecutable.PEReader]::new($Assembly)
    $kind = [System.Reflection.PortableExecutable.DebugDirectoryEntryType]::CodeView
    $entry = $reader.ReadDebugDirectory() | Where-Object { $_.Type -eq $kind } | Select-Object -First 1
    if (-not $entry) { return $null }
    $data = $reader.ReadCodeViewDebugDirectoryData($entry)
    return [Convert]::ToHexString($data.Guid.ToByteArray()) + [Convert]::ToHexString([BitConverter]::GetBytes($entry.Stamp))
}

try {
    if (-not $FeedDirectory) {
        $FeedDirectory = Join-Path $work 'feed'
        New-Item -ItemType Directory -Force $FeedDirectory | Out-Null
        Write-Host "== Packing Surly.Curl.Api and Surly.Libcurl $Version"
        foreach ($project in 'Hosts/Api/Curl.Api', 'Hosts/Libcurl/Libcurl') {
            Invoke-Dotnet @('pack', (Join-Path $repositoryRoot $project), '-c', 'Release', "-p:Version=$Version",
                '-p:BundledProjectReferencesPrivateAssets=all', '-p:ContinuousIntegrationBuild=true', '-o', $FeedDirectory)
        }
    }

    $knownSourceUrl = $null
    foreach ($package in @(@{ Id = 'Surly.Curl.Api'; Main = 'Curl.Api.dll' }, @{ Id = 'Surly.Libcurl'; Main = 'Libcurl.dll' })) {
        Write-Host "== Checking $($package.Id) $Version"
        $nupkgPath = Join-Path $FeedDirectory "$($package.Id).$Version.nupkg"
        $snupkgPath = Join-Path $FeedDirectory "$($package.Id).$Version.snupkg"
        if (-not (Test-Path $nupkgPath)) { Add-Failure "$nupkgPath does not exist"; continue }
        if (-not (Test-Path $snupkgPath)) { Add-Failure "$($package.Id) has no .snupkg symbol package beside its .nupkg"; continue }

        $nupkg = Open-Zip $nupkgPath
        $snupkg = Open-Zip $snupkgPath
        try {
            $nuspecEntry = $nupkg.Entries | Where-Object { $_.FullName -like '*.nuspec' } | Select-Object -First 1
            $nuspecReader = [IO.StreamReader]::new($nuspecEntry.Open())
            try { $nuspec = [xml]$nuspecReader.ReadToEnd() } finally { $nuspecReader.Dispose() }
            $nuspecCommit = $nuspec.package.metadata.repository.commit
            if ($nuspecCommit -notmatch '^[0-9a-f]{40}$') { Add-Failure "$($package.Id) nuspec has no repository commit ($nuspecCommit)" }
            if ($nuspec.package.metadata.repository.url -ne 'https://github.com/StewartScottRogers/Curl') { Add-Failure "$($package.Id) nuspec repository url is $($nuspec.package.metadata.repository.url)" }

            $pdbEntries = @{}
            foreach ($entry in $snupkg.Entries) { if ($entry.FullName -like '*.pdb') { $pdbEntries[$entry.FullName] = $entry } }
            $assemblies = @($nupkg.Entries | Where-Object { $_.FullName -like 'lib/*.dll' })
            if ($assemblies.Count -eq 0) { Add-Failure "$($package.Id) holds no assemblies under lib/" }
            $checked = 0
            foreach ($assembly in $assemblies) {
                $pdbName = [IO.Path]::ChangeExtension($assembly.FullName, '.pdb')
                if (-not $pdbEntries.ContainsKey($pdbName)) { Add-Failure "$($assembly.FullName) has no PDB $pdbName in the .snupkg"; continue }

                $assemblyStream = Copy-EntryToMemory $assembly
                $assemblyId = Get-AssemblyPdbId $assemblyStream
                $pdbStream = Copy-EntryToMemory $pdbEntries[$pdbName]
                $provider = [System.Reflection.Metadata.MetadataReaderProvider]::FromPortablePdbStream($pdbStream)
                $pdb = $provider.GetMetadataReader()
                $pdbId = [Convert]::ToHexString([byte[]]$pdb.DebugMetadataHeader.Id)
                if ($assemblyId -ne $pdbId) { Add-Failure "$pdbName does not belong to $($assembly.FullName) (assembly asks for $assemblyId, PDB is $pdbId)"; continue }

                $sourceLinkJson = $null
                foreach ($handle in $pdb.CustomDebugInformation) {
                    $information = $pdb.GetCustomDebugInformation($handle)
                    if ($pdb.GetGuid($information.Kind) -eq $sourceLinkKind) { $sourceLinkJson = [Text.Encoding]::UTF8.GetString($pdb.GetBlobBytes($information.Value)) }
                }
                if (-not $sourceLinkJson) { Add-Failure "$pdbName has no Source Link information"; continue }
                $map = (ConvertFrom-Json $sourceLinkJson).documents.'/_/*'
                if (-not $map -or -not $map.StartsWith($rawPrefix) -or -not $map.EndsWith('/*')) { Add-Failure "$pdbName Source Link does not map to $rawPrefix<commit>/*: $sourceLinkJson"; continue }
                $commit = $map.Substring($rawPrefix.Length).TrimEnd('*').TrimEnd('/')
                if ($commit -ne $nuspecCommit) { Add-Failure "$pdbName Source Link commit $commit differs from the nuspec commit $nuspecCommit" }

                if ($assembly.Name -eq $package.Main) {
                    $withSequencePoints = 0
                    foreach ($methodHandle in $pdb.MethodDebugInformation) {
                        if (-not $pdb.GetMethodDebugInformation($methodHandle).SequencePointsBlob.IsNil) { $withSequencePoints++ }
                    }
                    if ($withSequencePoints -eq 0) { Add-Failure "$pdbName has no sequence points, so breakpoints and stepping cannot bind" }
                    else { Write-Host "$pdbName : $withSequencePoints methods with sequence points" }
                    foreach ($documentHandle in $pdb.Documents) {
                        $name = $pdb.GetString($pdb.GetDocument($documentHandle).Name)
                        if (-not $knownSourceUrl -and $name.StartsWith('/_/')) { $knownSourceUrl = $map.Substring(0, $map.Length - 1) + $name.Substring(3) }
                    }
                }
                $checked++
            }
            Write-Host "$($package.Id): $checked of $($assemblies.Count) assemblies have a matching PDB with Source Link to commit $nuspecCommit"
        }
        finally { $nupkg.Dispose(); $snupkg.Dispose() }
    }

    if ($ResolveSourceUrl) {
        if (-not $knownSourceUrl) { Add-Failure 'no source document URL to resolve' }
        else {
            Write-Host "== Resolving $knownSourceUrl"
            try {
                $response = Invoke-WebRequest -Uri $knownSourceUrl -Method Head -UseBasicParsing
                Write-Host "Source Link URL answered $([int]$response.StatusCode)"
            }
            catch { Add-Failure "the Source Link URL $knownSourceUrl does not resolve: $($_.Exception.Message)" }
        }
    }

    if ($failures.Count -eq 0) {
        Write-Host '== Running a JIT consumer with managed disassembly'
        $publish = Join-Path $work 'publish'
        $packages = Join-Path $work 'packages'
        $jitOutput = Join-Path $work 'jit-disasm.txt'
        Invoke-Dotnet @('publish', $consumerProject, '-c', 'Release', '-p:PublishAot=false', "-p:SurlyVersion=$Version",
            "-p:RestoreAdditionalProjectSources=$FeedDirectory", "-p:RestorePackagesPath=$packages", '-o', $publish)
        Invoke-Dotnet @((Join-Path $publish 'AotConsumer.dll')) -Environment @{
            DOTNET_JitDisasm = 'Curl.Api.CurlClient:* Libcurl.Easy.CurlEasy:*'; DOTNET_JitStdOutFile = $jitOutput }
        $disassembly = if (Test-Path $jitOutput) { Get-Content $jitOutput -Raw } else { '' }
        foreach ($type in 'Curl.Api.CurlClient', 'Libcurl.Easy.CurlEasy') {
            if ($disassembly -notmatch [regex]::Escape("Assembly listing for method ${type}:")) { Add-Failure "the JIT printed no disassembly for $type methods" }
        }
        if ($disassembly -match 'Assembly listing for method') { Write-Host "JIT disassembly: $(([regex]::Matches($disassembly, 'Assembly listing for method')).Count) methods listed" }
    }

    if ($failures.Count -gt 0) { throw "Test A failed with $($failures.Count) problem(s):`n" + ($failures -join "`n") }
    Write-Host 'PASS: Test A: PDBs match, Source Link maps to the commit, sequence points exist and the JIT disassembles Curl methods.'
}
finally {
    if ($KeepWork) { Write-Host "Work folder kept: $work" }
    else { Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue }
}
