<#
.SYNOPSIS
  Writes resources.json, the machine-readable list of every file in a Curl release.

.DESCRIPTION
  Run by release.yml after every file of the release is in -DistDirectory, so the list is
  made from the files actually attached and can never name a file that does not exist.
  Test-ResourcesJson.ps1 checks the result in the same run.

  resources.json format (schema 1), UTF-8, no byte order mark:
    schema     1
    name       "Curl"
    version    the version stamped into the packages
    commit     the commit the build was made from
    release    URL of the release page
    resources  one entry for every file in the release except resources.json itself:
      name      what the file is, for example "curl (win-x64)"
      kind      cli             the curl command-line tool, one native archive per platform
                mcp-server      a Curl.Mcp NuGet package (the tool, or one platform's native binary)
                dotnet-tool     a Surly.Curl NuGet package (the tool, or one platform's curl)
                dotnet-library  a Curl.Api or Libcurl NuGet package, platform-neutral
                symbols         a .snupkg (portable PDBs of a library) or an archive of the native
                                symbols of one native-AOT binary (BL-6868, BL-6869)
                checksums       SHA256SUMS, covering the curl archives and the .nupkg files
                ai-help         ai-help.md, the output of "curl --ai-help all" from this build
      platform  a runtime identifier (win-x64, win-arm64, linux-x64, linux-arm64, osx-x64,
                osx-arm64) or "any"
      file      the file name
      url       where to download it: <repository>/releases/download/<tag>/<file>
      sha256    lowercase hex SHA-256 of the file
      size      size of the file in bytes
      use       one line on how to run or reference it
      docs      a URL to its documentation
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$DistDirectory,
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$Commit,
    [Parameter(Mandatory)][string]$Repository,
    [Parameter(Mandatory)][string]$Tag
)
$ErrorActionPreference = 'Stop'

$site = "https://github.com/$Repository"
$releasePage = "$site/releases/tag/$Tag"
$blob = "$site/blob/master"
# nuget installs skip a version with a hyphen unless they are told to take a pre-release.
$prereleaseFlag = if ($Version.Contains('-')) { ' --prerelease' } else { '' }

function Get-ResourceDescription([string]$File) {
    switch -Regex ($File) {
        '^Surly\.(?<package>Curl\.Api|Libcurl)\.\d.*\.snupkg$' {
            $package = $Matches['package']
            return @{ name = "$package symbols"; kind = 'symbols'; platform = 'any'
                use = "The portable PDBs of Surly.$package with Source Link to this commit's source, for debugging into it. nuget.org takes it with the package; to step into the code from a package source folder, keep it beside the nupkg file."
                docs = "$blob/DOWNLOAD.md" }
        }
        '^curl-(?<product>mcp|tool)?-?(?<rid>(win|linux|osx)-(x64|arm64))-symbols\.(zip|tar\.gz)$' {
            $rid = $Matches['rid']
            $product = switch ($Matches['product']) { 'mcp' { 'Curl.Mcp' } 'tool' { 'Surly.Curl' } default { 'curl' } }
            $holds = if ($rid -like 'win-*') { 'the native .pdb' } elseif ($rid -like 'linux-*') { 'the .dbg' } else { 'the .dSYM bundle' }
            return @{ name = "$product native symbols ($rid)"; kind = 'symbols'; platform = $rid
                use = "Extract the archive: it holds $holds of the native binary of $product for $rid, and symbols-id.txt with the identifier (PDB GUID and age, GNU build-id or Mach-O UUID) the release checked against the binary. Put it beside the binary, or point the debugger at it, to see source lines and disassemble the released code."
                docs = "$blob/DOWNLOAD.md" }
        }
        '^curl-(?<rid>[a-z0-9-]+)\.(zip|tar\.gz)$' {
            $rid = $Matches['rid']
            $exe = if ($rid -like 'win-*') { 'curl.exe' } else { 'curl' }
            return @{ name = "curl ($rid)"; kind = 'cli'; platform = $rid
                use = "Extract the archive and run $exe; it takes curl's options and gives curl's output."
                docs = "$blob/DOWNLOAD.md" }
        }
        '^Surly\.Curl\.Mcp\.(?<rid>(win|linux|osx)-(x64|arm64))\.\d' {
            $rid = $Matches['rid']
            return @{ name = "Curl.Mcp native binary ($rid)"; kind = 'mcp-server'; platform = $rid
                use = 'Installed for you by the Curl.Mcp tool package; install that one, not this.'
                docs = "$blob/Hosts/Mcp/Curl.Mcp/README.md" }
        }
        '^Surly\.Curl\.Mcp\.\d' {
            return @{ name = 'Curl.Mcp'; kind = 'mcp-server'; platform = 'any'
                use = "Put every Curl.Mcp nupkg file in one folder and run the server over stdio with: dnx Surly.Curl.Mcp --yes$prereleaseFlag --add-source <folder>."
                docs = "$blob/Hosts/Mcp/Curl.Mcp/README.md" }
        }
        '^Surly\.Curl\.(?<rid>(win|linux|osx)-(x64|arm64))\.\d' {
            $rid = $Matches['rid']
            return @{ name = "Surly.Curl platform package ($rid)"; kind = 'dotnet-tool'; platform = $rid
                use = 'Installed for you by the Surly.Curl tool package; install that one, not this.'
                docs = "$blob/DOWNLOAD.md" }
        }
        '^Surly\.Curl\.\d' {
            return @{ name = 'Surly.Curl'; kind = 'dotnet-tool'; platform = 'any'
                use = 'Put every Surly.Curl nupkg file in one folder and run curl with: dnx Surly.Curl@<version> --yes --source <folder> -- <curl arguments>. In PowerShell write the separator as ''--''.'
                docs = "$blob/DOWNLOAD.md" }
        }
        '^Surly\.Curl\.Api\.\d' {
            return @{ name = 'Curl.Api'; kind = 'dotnet-library'; platform = 'any'
                use = "Use the folder holding the nupkg file as a package source, then: dotnet add package Surly.Curl.Api$prereleaseFlag. For new .NET code."
                docs = "$blob/Hosts/Api/Curl.Api/README.md" }
        }
        '^Surly\.Libcurl\.\d' {
            return @{ name = 'Libcurl'; kind = 'dotnet-library'; platform = 'any'
                use = "Use the folder holding the nupkg file as a package source, then: dotnet add package Surly.Libcurl$prereleaseFlag. For porting C code that uses libcurl."
                docs = "$blob/Hosts/Libcurl/Libcurl/README.md" }
        }
        '^SHA256SUMS$' {
            return @{ name = 'SHA256SUMS'; kind = 'checksums'; platform = 'any'
                use = 'Check downloads with: sha256sum --check --ignore-missing SHA256SUMS (each line is "<sha256>  <file>").'
                docs = "$blob/DOWNLOAD.md" }
        }
        '^ai-help\.md$' {
            return @{ name = 'ai-help.md'; kind = 'ai-help'; platform = 'any'
                use = 'Read it: Markdown help for AI agents, the output of "curl --ai-help all" from this build.'
                docs = "$blob/DOWNLOAD.md" }
        }
        default { throw "No description for release file '$File': add it to New-ResourcesJson.ps1" }
    }
}

$files = Get-ChildItem -LiteralPath $DistDirectory -File |
    Where-Object { $_.Name -ne 'resources.json' } | Sort-Object Name
$resources = foreach ($file in $files) {
    $d = Get-ResourceDescription $file.Name
    [ordered]@{
        name = $d.name; kind = $d.kind; platform = $d.platform; file = $file.Name
        url = "$site/releases/download/$Tag/$($file.Name)"
        sha256 = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        size = $file.Length; use = $d.use; docs = $d.docs
    }
}
$document = [ordered]@{
    schema = 1; name = 'Curl'; version = $Version; commit = $Commit
    release = $releasePage; resources = @($resources)
}
$json = $document | ConvertTo-Json -Depth 5
[IO.File]::WriteAllText((Join-Path (Resolve-Path $DistDirectory) 'resources.json'), $json + "`n", [Text.UTF8Encoding]::new($false))
Write-Host "resources.json lists $(@($resources).Count) files"
