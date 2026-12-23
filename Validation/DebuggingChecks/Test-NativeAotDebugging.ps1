<#
.SYNOPSIS
    Test B (BL-6871): proves a Native AOT binary built from the Surly packages can be debugged at machine level.

.DESCRIPTION
    Test A (Test-ManagedDebugging.ps1) checks managed symbols; it never stands in for this test, because a
    Native AOT binary holds machine code that only native symbols describe. This test:
      1. runs Validation/AotConsumer/Test-AotConsumer.ps1, which packs the libraries, publishes the consumer
         with PublishAot=true, fails on any warning of the publish, and runs the native binary (it must exit 0);
      2. runs .github/release/Save-NativeSymbols.ps1 (BL-6869) on the published binary, which throws unless a
         native symbol file exists beside it and carries the binary's identifier: Windows PDB GUID and age,
         Linux GNU build-id of the .dbg, macOS UUID of the .dSYM;
      3. disassembles a known Curl method out of the binary with the platform's own tool, using the symbol
         file to find it: dumpbin /disasm on Windows (it reads the PDB), objdump -d on Linux and otool -tV on
         macOS (the address and size come from the .dbg or the .dSYM symbol table). It fails when the method
         has no symbol or no instructions.
      4. reports, as information only, whether the symbols carry source line records for a Curl source file
         (Linux and macOS DWARF; the Windows PDB line records are read by the debugger, see the document).
    The interactive debugger steps are in Documentation/Developer/Debugging-NuGet-And-Native-AOT.md.
    Needs PowerShell 7 (pwsh) and, on Windows, Visual Studio's dumpbin (found with vswhere).

.PARAMETER RuntimeIdentifier
    The runtime to publish for. Defaults to the one of the machine running the script.

.PARAMETER KeepWork
    Keeps the temporary folder (publish output, disassembly).
#>
[CmdletBinding()]
param(
    [string] $RuntimeIdentifier = '',
    [switch] $KeepWork
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$methodPattern = 'CurlClient__Create'   # the AOT symbol of Curl.Api.CurlClient.Create: <assembly>_<namespace>_<type>__<method>

$onWindows = [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)
$onMac = [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::OSX)
if (-not $RuntimeIdentifier) {
    $architecture = ([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture).ToString().ToLowerInvariant()
    $operatingSystem = if ($onWindows) { 'win' } elseif ($onMac) { 'osx' } else { 'linux' }
    $RuntimeIdentifier = "$operatingSystem-$architecture"
}

$work = Join-Path ([IO.Path]::GetTempPath()) ('native-debugging-' + [Guid]::NewGuid().ToString('N'))
$publish = Join-Path $work 'publish'
New-Item -ItemType Directory -Force $publish | Out-Null

# Runs a native tool and returns its output lines; a non-zero exit code is a failure.
function Invoke-Tool([string] $Tool, [string[]] $Arguments) {
    $lines = & $Tool @Arguments 2>&1 | ForEach-Object { "$_" }
    if ($LASTEXITCODE -ne 0) { throw "$Tool $($Arguments -join ' ') failed with exit code $LASTEXITCODE" }
    return $lines
}

# Fails when a method has no instructions; otherwise prints the first few.
function Assert-Disassembly([string[]] $Instructions, [string] $What) {
    if ($Instructions.Count -lt 1) { throw "$What has no disassembly: the symbols do not lead to machine code" }
    Write-Host "Disassembly of $What ($($Instructions.Count) instructions), first lines:"
    $Instructions | Select-Object -First 6 | ForEach-Object { Write-Host "  $_" }
}

function Test-WindowsDisassembly([string] $Binary) {
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
    if (-not (Test-Path $vswhere)) { throw 'vswhere.exe is not installed, so dumpbin cannot be found' }
    $dumpbin = & $vswhere -latest -find '**\Hostx64\x64\dumpbin.exe' | Select-Object -First 1
    if (-not $dumpbin) { $dumpbin = & $vswhere -latest -products '*' -find '**\Hostx64\x64\dumpbin.exe' | Select-Object -First 1 }
    if (-not $dumpbin) { throw 'Visual Studio dumpbin.exe was not found (install the C++ build tools)' }
    $listing = Join-Path $work 'dumpbin-disasm.txt'
    Write-Host "== dumpbin /disasm $Binary (the PDB beside it names the methods)"
    & $dumpbin /disasm /nologo $Binary > $listing
    if ($LASTEXITCODE -ne 0) { throw "dumpbin /disasm failed with exit code $LASTEXITCODE" }
    $reader = [IO.StreamReader]::new($listing)
    try {
        $label = $null
        $instructions = [Collections.Generic.List[string]]::new()
        while ($null -ne ($line = $reader.ReadLine())) {
            if (-not $label) { if ($line -match "^[A-Za-z_][\w]*$methodPattern\w*:$") { $label = $line.TrimEnd(':') } }
            elseif ($line -match '^\s+[0-9A-F]{16}: ') { $instructions.Add($line.Trim()) }
            else { break }
        }
    }
    finally { $reader.Dispose() }
    if (-not $label) { throw "dumpbin found no symbol matching *$methodPattern* in the disassembly: the PDB does not name Curl methods" }
    Assert-Disassembly $instructions $label
}

function Test-ElfDisassembly([string] $Binary, [string] $Symbols) {
    Write-Host "== readelf -sW $Symbols, then objdump -d $Binary"
    # The ELF symbol carries its assembly and namespace before the type: Curl_Api_Curl_Api_CurlClient__Create.
    # Only a function that has a size: the exception data (_lsda0...) and delegate helpers (__DelegateCtor...) of a method carry its name too.
    $symbolLine = Invoke-Tool 'readelf' @('-sW', $Symbols) | Where-Object { $_ -match "^\s*\d+:\s+[0-9a-f]+\s+(?!0\s)\S+\s+FUNC\s.*\s[A-Za-z]\w*$methodPattern\w*$" } | Select-Object -First 1
    if (-not $symbolLine) { throw "the .dbg has no function with a size matching *$methodPattern*" }
    $columns = ($symbolLine.Trim() -split '\s+')
    $start = [Convert]::ToUInt64($columns[1], 16)
    $size = [uint64]$columns[2]
    $stop = $start + $size
    $text = Invoke-Tool 'objdump' @('-d', '--no-show-raw-insn', ('--start-address=0x{0:x}' -f $start), ('--stop-address=0x{0:x}' -f $stop), $Binary)
    Assert-Disassembly @($text | Where-Object { $_ -match '^\s+[0-9a-f]+:\s' } | ForEach-Object { $_.Trim() }) $columns[-1]
}

function Test-MachDisassembly([string] $Binary, [string] $DsymBundle) {
    Write-Host "== nm -m on the dSYM, then objdump -d $Binary"
    $dwarfFile = Get-ChildItem (Join-Path $DsymBundle 'Contents/Resources/DWARF') -File | Select-Object -First 1
    # Native AOT puts compiled C# methods in __TEXT,__managedcode. The other sections hold a method's exception data (_lsda0...) and
    # delegate helpers (___DelegateCtor...), which carry its name too, and so do its _fram<n>_ parts in the same section.
    $symbolLine = Invoke-Tool 'nm' @('-n', '-m', $dwarfFile.FullName) | Where-Object { $_ -match "\(__TEXT,__managedcode\)\s.*\s_(?!fram\d)[A-Za-z]\w*$methodPattern\w*$" } | Select-Object -First 1
    if (-not $symbolLine) { throw "the dSYM has no compiled method matching *$methodPattern* in __TEXT,__managedcode" }
    $columns = ($symbolLine.Trim() -split '\s+')
    $start = [Convert]::ToUInt64($columns[0], 16)
    # Mach-O symbols have no size, so the first 40 instructions (4 bytes each) from the method's address stand for it.
    $text = Invoke-Tool 'objdump' @('-d', '--no-show-raw-insn', ('--start-address=0x{0:x}' -f $start), ('--stop-address=0x{0:x}' -f ($start + 160)), $Binary)
    Assert-Disassembly @($text | Where-Object { $_ -match '^\s*[0-9a-f]+:\s' } | ForEach-Object { $_.Trim() }) $columns[-1]
}
# Source line records are information only: where the symbols carry them, a native debugger steps in the .cs file.
function Show-SourceLines([string] $Binary, [string] $Symbols) {
    try {
        $hits = if ($onMac) { Invoke-Tool 'dwarfdump' @('--debug-line', $Symbols) }
                elseif (-not $onWindows) { Invoke-Tool 'objdump' @('--dwarf=decodedline', $Symbols) }
                else { @() }
        $count = @($hits | Where-Object { $_ -match 'CurlClient\.cs' }).Count
        if ($onWindows) { Write-Host 'INFO: source-level debugging on Windows reads the PDB line records in Visual Studio or WinDbg (see the document).' }
        elseif ($count -gt 0) { Write-Host "INFO: the symbols hold $count line records naming CurlClient.cs: source-level stepping is available." }
        else { Write-Host 'INFO: the symbols hold no line records for CurlClient.cs: only machine-level debugging is available on this platform.' }
    }
    catch { Write-Host "INFO: source line records could not be listed: $($_.Exception.Message)" }
}

try {
    Write-Host "== Test B for ${RuntimeIdentifier}: publish native AOT and run it"
    & (Join-Path $repositoryRoot 'Validation/AotConsumer/Test-AotConsumer.ps1') -RuntimeIdentifier $RuntimeIdentifier -PublishDirectory $publish

    $binaryName = if ($onWindows) { 'AotConsumer.exe' } else { 'AotConsumer' }
    $binary = Join-Path $publish $binaryName
    Write-Host '== Checking the native symbols belong to the binary'
    & (Join-Path $repositoryRoot '.github/release/Save-NativeSymbols.ps1') -BinaryPath $binary -SymbolsDirectory $publish `
        -ArchiveName "AotConsumer-$RuntimeIdentifier-symbols" -OutputDirectory (Join-Path $work 'archive')

    if ($onWindows) { Test-WindowsDisassembly $binary; $symbols = Join-Path $publish 'AotConsumer.pdb' }
    elseif ($onMac) { $symbols = Join-Path $publish 'AotConsumer.dSYM'; Test-MachDisassembly $binary $symbols }
    else { $symbols = Join-Path $publish 'AotConsumer.dbg'; Test-ElfDisassembly $binary $symbols }
    Show-SourceLines $binary $symbols

    Write-Host "PASS: Test B: the native AOT binary for $RuntimeIdentifier runs, its native symbols match it, and a Curl method disassembles."
}
finally {
    if ($KeepWork) { Write-Host "Work folder kept: $work" }
    else { Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue }
}
